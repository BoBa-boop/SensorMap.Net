using SensorMap.PLC.Addressing;
using SensorMap.PLC.Connection;
using SensorMap.PLC.Drivers;
using SensorMap.PLC.Signals;
using System;
using System.Collections.Generic;
using System.Reactive.Linq;
using System.Linq;
using System.Reactive.Subjects;
using System.Text;
using System.Threading.Tasks;

namespace SensorMap.PLC.Pooling
{
    /// <summary>
    /// Сессия связи с одним контроллером. Держит единственное соединение и гарантирует,
    /// что запросы к нему идут строго по одному (драйверы не рассчитаны на параллельные вызовы, а у ПЛК мало соединений).
    /// Если связи нет, пробует подключиться заново с растущей паузой (по умолчанию  5, 10 секунд);
    /// пока пауза не прошла, не дёргает контроллер, а сразу возвращает значения с качеством NoConnection.
    /// Любой сбой чтения или превышение таймаута закрывает соединение и переводит сессию в Faulted.
    /// Исключения от драйвера наружу не выходят: потребитель всегда получает список значений.
    /// Отмена через CancellationToken пробрасывается как OperationCanceledException.
    /// </summary>
    public sealed class ControllerSession : IAsyncDisposable
    {
        private static readonly TimeSpan[] DefaultBackoff =
        {
        TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10)
        };

        private readonly Func<IControllerDriver> _driverFactory;
        private readonly ConnectionSettings _settings;
        private readonly TimeSpan[] _backoff;
        private readonly TimeProvider _time;
        private readonly SemaphoreSlim _gate = new(1, 1);
        private readonly BehaviorSubject<ConnectionState> _state = new(ConnectionState.Disconnected);

        private IControllerDriver? _driver;
        private int _failures;
        private DateTimeOffset _nextAttempt = DateTimeOffset.MinValue;
        private bool _disposed;
        private string? lastError;
        private string? lastException;

        /// <param name="driverFactory">Создаёт новый драйвер; вызывается при каждом (пере)подключении.</param>
        /// <param name="settings">Параметры подключения.</param>
        /// <param name="backoff">Паузы между попытками подключения; последняя повторяется.</param>
        /// <param name="timeProvider">Источник времени (для тестов).</param>
        public ControllerSession(Func<IControllerDriver> driverFactory, ConnectionSettings settings,
            TimeSpan[]? backoff = null, TimeProvider? timeProvider = null)
        {
            _driverFactory = driverFactory;
            _settings = settings;
            _backoff = backoff is { Length: > 0 } ? backoff : DefaultBackoff;
            _time = timeProvider ?? TimeProvider.System;
        }
        /// <summary>Текущее исключение.</summary>
        public string? LastException { get => lastException; set => lastException = value; }
        /// <summary>Текущее ошибка.</summary>
        public string? LastError { get => lastError; set => lastError = value; }
        /// <summary>Текущее состояние соединения.</summary>
        public ConnectionState State => _state.Value;

        /// <summary>Поток изменений состояния (без повторов подряд). Подписчику сразу приходит текущее состояние.</summary>
        public IObservable<ConnectionState> StateChanged => _state.DistinctUntilChanged();

        /// <summary>Читает значения по адресам через единственное соединение; при проблемах со связью возвращает NoConnection.</summary>
        public async Task<IReadOnlyList<SignalValue>> ReadAsync(
            IReadOnlyList<SignalAddress> addresses, CancellationToken cancellationToken)
        {
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (_disposed) return NoConnection(addresses);

                if (_driver is null)
                {
                    if (_time.GetUtcNow() < _nextAttempt) return NoConnection(addresses);
                    if (!await TryConnectAsync(cancellationToken).ConfigureAwait(false))
                        return NoConnection(addresses);
                }

                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                cts.CancelAfter(_settings.Timeout);
                try
                {
                    var values = await _driver!.ReadAsync(addresses, cts.Token).ConfigureAwait(false);
                    _failures = 0;
                    lastError = null;
                    lastException = null;
                    return values;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw; // отмена снаружи, не сбой связи
                }
                catch (Exception ex)
                {
                    await DropConnectionAsync().ConfigureAwait(false);
                    RegisterFailure();
                    lastError = ConnectionErrorFormatter.Describe(ex,_settings.Host);
                    lastException = ex.Message;
                    return NoConnection(addresses);
                }
            }
            finally
            {
                _gate.Release();
            }
        }

        private async Task<bool> TryConnectAsync(CancellationToken cancellationToken)
        {
            _state.OnNext(ConnectionState.Connecting);
            var driver = _driverFactory();
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                cts.CancelAfter(_settings.Timeout);
                await driver.ConnectAsync(_settings, cts.Token).ConfigureAwait(false);
                _driver = driver;
                _failures = 0;
                _state.OnNext(ConnectionState.Connected);
                lastError = null;
                lastException = null;
                return true;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                await driver.DisposeAsync().ConfigureAwait(false);
                _state.OnNext(ConnectionState.Disconnected);
                throw;
            }
            catch (Exception ex)
            {
                await driver.DisposeAsync().ConfigureAwait(false);
                RegisterFailure();
                lastError = ConnectionErrorFormatter.Describe(ex, _settings.Host);
                lastException = ex.Message;
                return false;
            }
        }

        private async Task DropConnectionAsync()
        {
            var driver = _driver;
            _driver = null;
            if (driver is null) return;
            try { await driver.DisposeAsync().ConfigureAwait(false); }
            catch {  }
        }

        /// <summary>Увеличивает счётчик неудач, назначает время следующей попытки и переводит сессию в Faulted.</summary>
        private void RegisterFailure()
        {
            _failures++;
            var delay = _backoff[Math.Min(_failures - 1, _backoff.Length - 1)];
            _nextAttempt = _time.GetUtcNow() + delay;
            _state.OnNext(ConnectionState.Faulted);
        }

        private IReadOnlyList<SignalValue> NoConnection(IReadOnlyList<SignalAddress> addresses)
        {
            var now = _time.GetUtcNow();
            var result = new SignalValue[addresses.Count];
            for (var i = 0; i < addresses.Count; i++)
                result[i] = SignalValue.Empty(addresses[i], SignalQuality.NoConnection);
            return result;
        }

        public async ValueTask DisposeAsync()
        {
            await _gate.WaitAsync().ConfigureAwait(false);
            try
            {
                if (_disposed) return;
                _disposed = true;
                await DropConnectionAsync().ConfigureAwait(false);
                _state.OnNext(ConnectionState.Disconnected);
                _state.OnCompleted();
            }
            finally
            {
                _gate.Release();
            }
        }
    }
}
