using System.Security.Cryptography;

namespace tesis.Backend.Infrastructure.Security;

/// <summary>
/// Genera contraseñas temporales aleatorias criptográficamente seguras, garantizando por construcción
/// al menos una mayúscula, una minúscula, un dígito y un símbolo (cumple la política de complejidad
/// exigida en el cambio de contraseña obligatorio de primer ingreso).
/// </summary>
public static class SecureTempPasswordGenerator
{
    private const string Upper = "ABCDEFGHJKLMNPQRSTUVWXYZ"; // sin I/O para evitar confusión visual
    private const string Lower = "abcdefghijkmnpqrstuvwxyz";
    private const string Digits = "23456789";
    private const string Symbols = "!@#$%^&*-_+=";
    private const string AllChars = Upper + Lower + Digits + Symbols;

    public static string Generate(int length = 12)
    {
        length = Math.Max(length, 8);

        var chars = new char[length];
        chars[0] = Pick(Upper);
        chars[1] = Pick(Lower);
        chars[2] = Pick(Digits);
        chars[3] = Pick(Symbols);

        for (var i = 4; i < length; i++)
        {
            chars[i] = Pick(AllChars);
        }

        // Baraja el resultado para que los 4 caracteres garantizados no queden siempre en las mismas posiciones.
        for (var i = chars.Length - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(i + 1);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }

        return new string(chars);
    }

    private static char Pick(string alphabet) => alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
}
