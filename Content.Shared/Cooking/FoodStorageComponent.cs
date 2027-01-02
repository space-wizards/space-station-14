namespace Content.Shared.Cooking;
using Content.Shared.Whitelist;
using Robust.Shared.Audio;
using Robust.Shared.GameObjects;

[RegisterComponent]
public sealed partial class FoodStorageComponent : Component
{
    /// <summary>
    /// The container ID that this food entity stores stuff in
    /// </summary>
    [DataField] public string Container = "food_inventory";
    
    /// <summary>
    /// Whitelist for what entities can be inserted
    /// </summary>
    [DataField]
    public EntityWhitelist? Whitelist;

    /// <summary>
    /// Blacklist for what entities can be inserted
    /// </summary>
    [DataField]
    public EntityWhitelist? Blacklist;

    /// <summary>
    /// The sound played on inserting an item into the fridge
    /// </summary>
    [DataField]
    public SoundSpecifier? InsertSound;
}