using SensorMap.PLC.Addressing;
using SensorMap.PLC.Signals;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Subjects;
using System.Text;
using System.Threading.Tasks;
using System.Reactive.Linq;
using SensorMap.PLC.Polling;

namespace SensorMap.PLC.Pooling
{
    /// <summary>
    /// Циклический опрос набора адресов через <see cref="ControllerSession"/>. Раз в период читает все
    /// выбранные адреса и публикует результат в потоке <see cref="Values"/> (Rx). Набор адресов можно менять
    /// на лету через <see cref="SetAddresses"/>, например при переключении схемы: читаются только нужные сигналы.
    /// Циклы не накладываются: если чтение дольше периода, пропущенные тики пропускаются.
    /// Значения публикуются в потоке фонового опроса, поэтому в WPF перед обновлением интерфейса
    /// нужно добавить ObserveOn(Dispatcher), чтобы медленный подписчик не тормозил опрос.
    /// Сессией poller не владеет и не закрывает её.
    /// </summary>
    public sealed class SignalPoller : IAsyncDisposable
    {
        private readonly ControllerSession _session;
        private readonly TimeSpan _interval;
        private readonly Subject<IReadOnlyList<SignalValue>> _values = new();

        private SignalAddress[] _addresses = Array.Empty<SignalAddress>();
        private CancellationTokenSource? _cts;
        private Task? _loop;

        public SignalPoller(ControllerSession session, TimeSpan interval)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(interval, PollingLimits.MinLimit);
            _session = session;
            _interval = interval;
        }

        /// <summary>Поток результатов опроса: после каждого цикла приходит список значений по всем читаемым адресам.</summary>
        public IObservable<IReadOnlyList<SignalValue>> Values => _values.AsObservable();

        /// <summary>Заменяет набор читаемых адресов (дубликаты убираются). Пустой набор приостанавливает чтение.</summary>
        public void SetAddresses(IEnumerable<SignalAddress> addresses) =>
            Volatile.Write(ref _addresses, addresses.Distinct().ToArray());

        /// <summary>Запускает фоновый опрос. Повторный вызов ничего не делает.</summary>
        public void Start()
        {
            if (_loop is not null) return;
            _cts = new CancellationTokenSource();
            var token = _cts.Token;
            _loop = Task.Run(() => RunAsync(token), token);
        }

        private async Task RunAsync(CancellationToken ct)
        {
            using var timer = new PeriodicTimer(_interval);
            try
            {
                do
                {
                    var snapshot = Volatile.Read(ref _addresses);
                    if (snapshot.Length == 0) continue;

                    IReadOnlyList<SignalValue> values;
                    try
                    {
                        values = await _session.ReadAsync(snapshot, ct).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested)
                    {
                        break;
                    }
                    catch (Exception)
                    {
                        // Непредвиденный сбой не должен останавливать опрос.
                        values = snapshot.Select(a => SignalValue.Empty(a, SignalQuality.Bad)).ToArray();
                    }
                    _values.OnNext(values);
                }
                while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false));
            }
            catch (OperationCanceledException)
            {
                // остановка
            }
        }

        /// <summary>Останавливает опрос и завершает поток Values.</summary>
        public async ValueTask DisposeAsync()
        {
            _cts?.Cancel();
            if (_loop is not null)
            {
                try { await _loop.ConfigureAwait(false); }
                catch (OperationCanceledException) { }
            }
            _cts?.Dispose();
            _cts = null;
            _loop = null;
            _values.OnCompleted();
            _values.Dispose();
        }
    }
}
