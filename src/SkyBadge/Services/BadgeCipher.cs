using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace SkyBadge.Services;

/// <summary>
/// 把徽章名单收成看不出原文的文本。同一台软件可以还原，记事本里不会直接出现名字和链接。
/// </summary>
public static class BadgeCipher
{
    public const string Magic = "SKYBADGE1";
    private static readonly byte[] Key = SHA256.HashData(Encoding.UTF8.GetBytes("SkyBadge/badges/v1"));

    public static bool IsProtected(string text)
        => text.TrimStart().StartsWith(Magic, StringComparison.Ordinal);

    public static string Protect(string plain)
    {
        using var aes = Aes.Create();
        aes.Key = Key;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;
        aes.GenerateIV();
        var plainBytes = Encoding.UTF8.GetBytes(plain);
        var cipher = aes.CreateEncryptor().TransformFinalBlock(plainBytes, 0, plainBytes.Length);
        var packed = new byte[aes.IV.Length + cipher.Length];
        Buffer.BlockCopy(aes.IV, 0, packed, 0, aes.IV.Length);
        Buffer.BlockCopy(cipher, 0, packed, aes.IV.Length, cipher.Length);
        return Magic + "\n" + Convert.ToBase64String(packed);
    }

    public static string Open(string stored)
    {
        if (!IsProtected(stored)) return stored;
        var breakAt = stored.IndexOf('\n');
        var payload = (breakAt < 0 ? stored[Magic.Length..] : stored[(breakAt + 1)..]).Trim();
        var packed = Convert.FromBase64String(payload);
        if (packed.Length <= 16) throw new InvalidDataException("徽章文件内容不完整。");
        using var aes = Aes.Create();
        aes.Key = Key;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;
        aes.IV = packed[..16];
        var plain = aes.CreateDecryptor().TransformFinalBlock(packed, 16, packed.Length - 16);
        return Encoding.UTF8.GetString(plain);
    }
}
