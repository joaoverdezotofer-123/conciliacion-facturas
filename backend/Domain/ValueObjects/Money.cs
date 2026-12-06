namespace tesis.Backend.Domain.ValueObjects;

/// <summary>
/// Utilidades para comparación de valores monetarios. Siempre se debe usar
/// <see cref="decimal"/> para dinero, nunca float ni double.
/// </summary>
public static class Money
{
    /// <summary>Tolerancia por defecto para considerar dos montos como equivalentes.</summary>
    public const decimal DefaultTolerance = 0.01m;

    public static bool AreEqual(decimal a, decimal b, decimal tolerance = DefaultTolerance)
        => Math.Abs(a - b) <= tolerance;
}
