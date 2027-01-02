namespace Content.Server.NPC.Queries.Curves;

/// <summary>
/// Adjusts the score (x) using a vertex form quadratic equation:
/// <para>ƒ(x) = <see cref="Slope"/> * (x - <see cref="XOffset"/>)^<see cref="Exponent"/> + <see cref="YOffset"/></para>
/// </summary>
public sealed partial class QuadraticCurve : IUtilityCurve
{
    /// <summary>
    /// Linear growth of the curve.
    /// </summary>
    [DataField]
    public float Slope = 1f;

    /// <summary>
    /// Exponential growth of the curve.
    /// </summary>
    [DataField]
    public float Exponent = 1f;

    /// <summary>
    /// The starting y position of the curve.
    /// </summary>
    [DataField]
    public float YOffset;

    /// <summary>
    /// The starting x position of the curve.
    /// </summary>
    [DataField]
    public float XOffset;
}
