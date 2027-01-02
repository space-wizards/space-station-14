using Content.Server.Storage.EntitySystems;
using Content.Server.Store.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Store;
using Content.Shared.Store.Components;
using Robust.Shared.Random;

namespace Content.Server.Traitor.Uplink.SurplusBundle;

public sealed partial class SurplusBundleSystem : EntitySystem
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private EntityStorageSystem _entityStorage = default!;
    [Dependency] private StoreSystem _store = default!;

    private readonly List<StoreListing> _listingCache = new();
    private readonly List<ListingData> _dataCache = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SurplusBundleComponent, MapInitEvent>(OnMapInit);
    }

    private void OnMapInit(EntityUid uid, SurplusBundleComponent component, MapInitEvent args)
    {
        if (!TryComp<StoreComponent>(uid, out var store))
            return;

        FillStorage((uid, component, store));
    }

    private void FillStorage(Entity<SurplusBundleComponent, StoreComponent> ent)
    {
        var cords = Transform(ent).Coordinates;
        _dataCache.Clear();
        GetRandomContent(ent, _dataCache);
        foreach (var item in _dataCache)
        {
            var dode = SpawnAtPosition(item.ProductEntity, cords);
            _entityStorage.Insert(dode, ent);
        }
    }

    // wow, is this leetcode reference?
    private void GetRandomContent(Entity<SurplusBundleComponent, StoreComponent> ent, List<ListingData> ret)
    {
        _listingCache.Clear();
        _store.GetAvailableListings(ent, null, ent.Comp2.Categories, ent.Owner, _listingCache);

        if (_listingCache.Count == 0)
            return;

        _listingCache.Sort(CostComparer);

        var totalCost = FixedPoint2.Zero;
        var index = 0;
        while (totalCost < ent.Comp1.TotalPrice)
        {
            // All data is sorted in price descending order
            // Find new item with the lowest acceptable price
            // All expansive items will be before index, all acceptable after
            var remainingBudget = ent.Comp1.TotalPrice - totalCost;
            while (_listingCache[index].Cost.Values.Sum() > remainingBudget)
            {
                index++;
                if (index >= _listingCache.Count)
                {
                    // Looks like no cheap items left
                    // It shouldn't be case for ss14 content
                    // Because there are 1 TC items
                    return;
                }
            }

            // Select random listing and add into crate
            var randomIndex = _random.Next(index, _listingCache.Count);
            var randomItem = _listingCache[randomIndex];
            ret.Add(randomItem.Data);
            totalCost += randomItem.Cost.Values.Sum();
        }
    }

    private static readonly IComparer<StoreListing> CostComparer = new CostComparerImpl();

    private sealed class CostComparerImpl : IComparer<StoreListing>
    {
        public int Compare(StoreListing x, StoreListing y)
        {
            var xSum = x.Cost.Values.Sum();
            var ySum = y.Cost.Values.Sum();
            return xSum.CompareTo(ySum);
        }
    }
}
