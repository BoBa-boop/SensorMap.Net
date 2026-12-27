using SensorMap.PLC.Addressing;
using SensorMap.PLC.Connection;
using SensorMap.PLC.Drivers;
using SensorMap.PLC.Drivers.S7;
using SensorMap.PLC.Pooling;
using System.Reactive.Linq;

var settings = new ConnectionSettings() 
{
    Host = "192.168.1.85",
    Protocol = "S7",
    PollInterval = TimeSpan.FromMilliseconds(50),
    Timeout = TimeSpan.FromSeconds(3),
    Parameters = new Dictionary<string, string>()
    {
        ["CpuType"] = "300",
        ["Rack"] = "0",
        ["Slot"] = "2"
    }
};

await using var session = new ControllerSession(()=>ControllerDriverFactory.Create(settings.Protocol),settings);
session.StateChanged.Subscribe(s => Console.WriteLine($"Состояние: {s}"));

var addresses = new List<SignalAddress>();
foreach (var text in new[] {"a136.0", "a136.1", "a136.2"})
{
    if (SignalAddressParser.TryParse(text, MemoryArea.Input, out var address, out var error))
        addresses.Add(address);
    else
        Console.WriteLine($"{text}:{error}");
}

var values = await session.ReadAsync(addresses, CancellationToken.None);
foreach (var item in values)
{
    Console.WriteLine($"{item.Address} = {item.Value} ({item.Quality})");
}

await using var poller = new SignalPoller(session, settings.PollInterval);
using var subscription = poller.Values
    .SelectMany(batch => batch)
    .GroupBy(v => v.Address)
    .SelectMany(g => g.DistinctUntilChanged())
    .Subscribe(v => Console.WriteLine($"{v.Address} = {v.Value} ({v.Quality})"));
poller.SetAddresses(addresses);
poller.Start();

Console.ReadKey();