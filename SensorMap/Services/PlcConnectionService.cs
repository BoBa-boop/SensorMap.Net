using ReactiveUI;
using SensorMap.Model;
using SensorMap.PLC.Connection;
using SensorMap.PLC.Pooling;
using SensorMap.PLC.Signals;
using ReactiveUI.SourceGenerators;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using SensorMap.PLC.Drivers.S7;
using System.Reactive.Linq;
using SensorMap.PLC.Addressing;
using SensorMap.PLC.Polling;
using System.Reactive.Subjects;

namespace SensorMap.Services
{
    public enum PlcLinkState { Disconnected, Connecting, Connected, Error }

    /// <summary>
    /// Одно соединение с ПЛК за раз: сессия + опрос выбранных адресов.
    /// Новое подключение сначала закрывает предыдущее.
    /// </summary>
    public sealed class PlcConnectionService : ReactiveObject, IAsyncDisposable
    {
        private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

        private readonly SemaphoreSlim _gate = new(1, 1);
        private readonly Subject<IReadOnlyList<SignalValue>> _values = new();
        // Контекст UI-потока: сервис создаётся в конструкторе ViewModel, то есть в UI-потоке
        private readonly SynchronizationContext? _ui = SynchronizationContext.Current;

        private ControllerSession? _session;
        private SignalPoller? _poller;
        private IDisposable? _stateSub;
        private IDisposable? _valuesSub;
        private PlcLinkState _state;
        private string? _lastError;
        private string? lastLoggedError;

        public PlcLinkState State
        {
            get => _state;
            private set => this.RaiseAndSetIfChanged(ref _state, value);
        }

        public string? LastError
        {
            get => _lastError;
            private set => this.RaiseAndSetIfChanged(ref _lastError, value);
        }

        /// <summary>Значения после каждого цикла опроса. Приходят из фонового потока: в UI нужен ObserveOn.</summary>
        public IObservable<IReadOnlyList<SignalValue>> Values => _values.AsObservable();

        public async Task ConnectAsync(Mechanism mechanism, TimeSpan interval,
                                       IReadOnlyCollection<SignalAddress> addresses)
        {
            if (!PollingLimits.IsEntryValue(interval))
                throw new ArgumentOutOfRangeException(nameof(interval));

            await _gate.WaitAsync();
            try
            {
                await StopAsync();

                var settings = new ConnectionSettings
                {
                    Protocol = string.IsNullOrWhiteSpace(mechanism.Protocol) ? "S7" : mechanism.Protocol!,
                    Host = mechanism.Host ?? string.Empty,
                    PollInterval = interval,
                    Parameters = mechanism.ConnectionParameters
                };

                LastError = null;
                State = PlcLinkState.Connecting;

                _session = new ControllerSession(
                    () => ControllerDriverFactory.Create(settings.Protocol), settings);

                // Skip(1): BehaviorSubject сразу отдаёт текущее состояние (Disconnected),
                // оно затёрло бы наш Connecting
                var states = _session.StateChanged.Skip(1);
                if (_ui != null) states = states.ObserveOn(_ui);
                _stateSub = states.Subscribe(s =>
                {
                    State = s switch
                    {
                        ConnectionState.Connected => PlcLinkState.Connected,
                        ConnectionState.Faulted => PlcLinkState.Error,
                        ConnectionState.Disconnected => PlcLinkState.Disconnected,
                        _ => PlcLinkState.Connecting
                    };
                    LastError = _session?.LastError;
                    if(s == ConnectionState.Faulted && LastError != lastLoggedError)
                    {
                        lastLoggedError = LastError;
                        Logger.Error(_session?.LastException, $"Ошибка связи с ПЛК {settings.Host}:{LastError}");
                    }
                    if (s == ConnectionState.Connected) lastLoggedError = null;
                });

                _poller = new SignalPoller(_session, interval);
                _poller.SetAddresses(addresses);
                _valuesSub = _poller.Values.Subscribe(_values.OnNext);
                _poller.Start();
            }
            finally { _gate.Release(); }
        }

        public async Task DisconnectAsync()
        {
            await _gate.WaitAsync();
            try { await StopAsync(); }
            finally { _gate.Release(); }
        }

        private async Task StopAsync()
        {
            _stateSub?.Dispose();
            _valuesSub?.Dispose();
            _stateSub = _valuesSub = null;

            if (_poller != null) await _poller.DisposeAsync();
            if (_session != null) await _session.DisposeAsync();
            _poller = null;
            _session = null;

            State = PlcLinkState.Disconnected;
        }

        public async ValueTask DisposeAsync() => await DisconnectAsync();
    }
}
