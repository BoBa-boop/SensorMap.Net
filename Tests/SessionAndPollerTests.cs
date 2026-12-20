using SensorMap.PLC.Addressing;
using SensorMap.PLC.Connection;
using SensorMap.PLC.Drivers.Simulation;
using SensorMap.PLC.Drivers;
using SensorMap.PLC.Pooling;
using SensorMap.PLC.Signals;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Tests
{
    /// <summary>Проверки сессии и опроса на симуляторе.</summary>
    public class SessionAndPollerTests
    {
        private static readonly SignalAddress Sensor = new(MemoryArea.Input, 0, 1, 2, SignalDataType.Bit);

        private static readonly ConnectionSettings Settings = new()
        {
            Timeout = TimeSpan.FromSeconds(1)
        };

        private static readonly TimeSpan[] FastBackoff = { TimeSpan.FromMilliseconds(30) };

        [Fact]
        public async Task Read_returns_good_values_from_simulator()
        {
            await using var session = new ControllerSession(() => new SimulationDriver(), Settings, FastBackoff);
            var values = await session.ReadAsync(new[] { Sensor }, CancellationToken.None);
            Assert.Equal(SignalQuality.Good, Assert.Single(values).Quality);
            Assert.Equal(ConnectionState.Connected, session.State);
        }

        [Fact]
        public async Task Lost_connection_gives_NoConnection_and_then_recovers()
        {
            var driver = new SimulationDriver();
            await using var session = new ControllerSession(() => driver, Settings, FastBackoff);

            await session.ReadAsync(new[] { Sensor }, CancellationToken.None);
            driver.SimulateFault = true;

            var lost = await session.ReadAsync(new[] { Sensor }, CancellationToken.None);
            Assert.Equal(SignalQuality.NoConnection, Assert.Single(lost).Quality);
            Assert.Equal(ConnectionState.Faulted, session.State);

            driver.SimulateFault = false;
            await Task.Delay(100); // пауза между попытками подключения прошла

            var back = await session.ReadAsync(new[] { Sensor }, CancellationToken.None);
            Assert.Equal(SignalQuality.Good, Assert.Single(back).Quality);
            Assert.Equal(ConnectionState.Connected, session.State);
        }

        [Fact]
        public async Task During_backoff_the_driver_is_not_called()
        {
            var created = 0;
            var driver = new SimulationDriver { SimulateFault = true };
            await using var session = new ControllerSession(
                () => { created++; return driver; }, Settings, new[] { TimeSpan.FromSeconds(30) });

            await session.ReadAsync(new[] { Sensor }, CancellationToken.None);
            await session.ReadAsync(new[] { Sensor }, CancellationToken.None);
            await session.ReadAsync(new[] { Sensor }, CancellationToken.None);

            Assert.Equal(1, created); // пока пауза не прошла, новых попыток подключения нет
        }

        [Fact]
        public async Task Requests_to_one_controller_never_run_in_parallel()
        {
            var driver = new CountingDriver();
            await using var session = new ControllerSession(() => driver, Settings, FastBackoff);

            await Task.WhenAll(Enumerable.Range(0, 10)
                .Select(_ => session.ReadAsync(new[] { Sensor }, CancellationToken.None)));

            Assert.Equal(1, driver.MaxConcurrent);
            Assert.Equal(10, driver.Calls);
        }

        [Fact]
        public async Task Poller_publishes_values_and_follows_address_changes()
        {
            await using var session = new ControllerSession(() => new SimulationDriver(), Settings, FastBackoff);
            await using var poller = new SignalPoller(session, TimeSpan.FromMilliseconds(20));

            var received = new List<IReadOnlyList<SignalValue>>();
            using var sub = poller.Values.Subscribe(v => { lock (received) received.Add(v); });

            poller.SetAddresses(new[] { Sensor, Sensor }); // дубликат убирается
            poller.Start();
            await Task.Delay(150);

            var other = new SignalAddress(MemoryArea.Output, 0, 4, 0, SignalDataType.Bit);
            poller.SetAddresses(new[] { other });
            await Task.Delay(150);

            lock (received)
            {
                Assert.True(received.Count >= 2);
                Assert.Single(received[0]);
                Assert.Equal(Sensor, received[0][0].Address);
                Assert.Equal(other, received[^1][0].Address);
            }
        }

        [Fact]
        public async Task Poller_with_empty_address_set_does_not_read()
        {
            await using var session = new ControllerSession(() => new SimulationDriver(), Settings, FastBackoff);
            await using var poller = new SignalPoller(session, TimeSpan.FromMilliseconds(20));
            var count = 0;
            using var sub = poller.Values.Subscribe(_ => Interlocked.Increment(ref count));

            poller.Start();
            await Task.Delay(100);

            Assert.Equal(0, count);
            Assert.Equal(ConnectionState.Disconnected, session.State);
        }

        /// <summary>Драйвер, который запоминает, сколько вызовов выполнялось одновременно.</summary>
        private sealed class CountingDriver : IControllerDriver
        {
            private int _current;
            public int MaxConcurrent;
            public int Calls;
            public ConnectionState State => ConnectionState.Connected;

            public Task ConnectAsync(ConnectionSettings settings, CancellationToken ct) => Task.CompletedTask;

            public async Task<IReadOnlyList<SignalValue>> ReadAsync(
                IReadOnlyList<SignalAddress> addresses, CancellationToken ct)
            {
                var now = Interlocked.Increment(ref _current);
                Interlocked.Increment(ref Calls);
                MaxConcurrent = Math.Max(MaxConcurrent, now);
                await Task.Delay(10, ct);
                Interlocked.Decrement(ref _current);
                return addresses.Select(a => new SignalValue(a, true, SignalQuality.Good)).ToArray();
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
