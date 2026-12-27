using System.Numerics;
using Content.Client.Stylesheets;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.Kitchen.UI;

/// <summary>
/// Helper class for populating ingredient grids.
/// </summary>
public static class IngredientGridHelper
{
    private static readonly Vector2 IngredientButtonSize = new(75, 75);

    /// <summary>
    /// Populates an ingredient grid with interactive entity buttons.
    /// </summary>
    public static void PopulateIngredientsGrid(
        GridContainer grid,
        IEntityManager entMan,
        IEnumerable<EntityUid> entities,
        Action<EntityUid> onPressed)
    {
        grid.Children.Clear();

        foreach (var entity in entities)
        {
            if (entMan.Deleted(entity))
                continue;

            var button = BuildIngredientButton(entMan, entity);
            button.OnPressed += _ => onPressed(entity);
            grid.AddChild(button);
        }
    }

    private static Button BuildIngredientButton(IEntityManager entMan, EntityUid entity)
    {
        var sprite = new SpriteView
        {
            Stretch = SpriteView.StretchMode.Fill
        };

        sprite.SetEntity(entity);

        var button = new Button
        {
            SetSize = IngredientButtonSize,
            RectClipContent = true,
            StyleClasses = { StyleClass.ButtonOpenBoth },
            ToolTip = entMan.GetComponent<MetaDataComponent>(entity).EntityName,
            Modulate = Color.White.WithAlpha(0.5f)
        };

        button.AddChild(sprite);
        return button;
    }
}
