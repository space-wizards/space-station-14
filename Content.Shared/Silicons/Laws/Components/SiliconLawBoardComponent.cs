using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.Shared.Silicons.Laws.Components;

/// <summary>
/// Tracks emagging and subverted-upload uses for a silicon law board.
/// </summary>
[RegisterComponent]
public sealed partial class SiliconLawBoardComponent : Component
{
    /// <summary>
    /// Whether this board has been emagged and can upload laws to subverted silicons.
    /// </summary>
    [DataField]
    public bool Emagged;

    /// <summary>
    /// Whether this board can be used an unlimited number of times on subverted silicons.
    /// </summary>
    [DataField]
    public bool UnlimitedUses;

    /// <summary>
    /// The prototype to spawn after all subverted-upload uses are exhausted.
    /// </summary>
    [DataField]
    public EntProtoId ItemAfterUse = "FoodBadRecipe";

    /// <summary>
    /// The number of times this board can be used to upload laws to subverted silicons.
    /// Ignored when <see cref="UnlimitedUses"/> is true.
    /// </summary>
    [DataField]
    public int SubvertedUses = 1;
}
