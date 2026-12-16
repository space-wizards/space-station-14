using Content.Shared.Cargo;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.Station.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server.Cargo.Components;

/// <summary>
/// Stores all of cargo orders for a particular station.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class StationCargoOrderDatabaseComponent : Component
{
    /// <summary>
    /// Maximum amount of orders a station is allowed, approved or not.
    /// </summary>
    [DataField]
    public int Capacity = 20;

    /// <summary>
    /// Every outstanding order on the station.
    /// </summary>
    [DataField]
    public List<CargoOrderData> Orders = new();

    /// <summary>
    /// Orders that have already been fully delivered and removed from <see cref="Orders"/>.
    /// </summary>
    [DataField]
    public List<CargoOrderData> DeliveredOrders = new();

    /// <summary>
    /// Used to determine unique order IDs.
    /// </summary>
    [ViewVariables]
    public int NumOrdersCreated;

    /// <summary>
    /// An all encompassing determiner of what markets can be ordered from.
    /// Not every console can order from every market, but a console can't order from a market not on this list.
    /// </summary>
    [DataField]
    public List<ProtoId<CargoMarketPrototype>> Markets = new()
    {
        "market",
    };

    // TODO: Can probably dump this
    /// <summary>
    /// The cargo shuttle assigned to this station.
    /// </summary>
    [DataField("shuttle")]
    public EntityUid? Shuttle;

    /// <summary>
    /// The paper-type prototype to spawn with the order information.
    /// </summary>
    [DataField]
    public EntProtoId PrinterOutput = "PaperCargoInvoice";

    /// <summary>
    /// How often approved orders are checked for delivery.
    /// </summary>
    [DataField]
    public TimeSpan OrderCheckDelay = TimeSpan.FromSeconds(10);

    /// <summary>
    /// The next time the periodic delivery check runs.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextOrderCheck;
}

/// <summary>
/// Event broadcast before a cargo order is fulfilled, allowing alternate systems to fulfill the order.
/// </summary>
[ByRefEvent]
public record struct FulfillCargoOrderEvent(Entity<StationDataComponent> Station, CargoOrderData Order)
{
    /// <summary>
    /// The station that placed the order.
    /// </summary>
    public readonly Entity<StationDataComponent> Station = Station;

    /// <summary>
    /// The <see cref="CargoOrderData"/> representing the order.
    /// </summary>
    public readonly CargoOrderData Order = Order;

    /// <summary>
    /// If this event has already been handled.
    /// </summary>
    public bool Handled = false;
}
