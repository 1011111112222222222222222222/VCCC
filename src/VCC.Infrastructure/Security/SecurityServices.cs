using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using VCC.Application.Common;
using VCC.Contracts.Identity;

namespace VCC.Infrastructure.Security;

public class JwtOptions
{
    public string Key { get; set; } = "";
    public string Issuer { get; set; } = "vcc-api";
    public string Audience { get; set; } = "vcc-web";
    public int ExpiryMinutes { get; set; } = 480;
}

public class SecurityOptions
{
    /// <summary>AES-256-GCM key for emailEnc / nameEnc (base64 32 bytes, 64 hex chars, or any passphrase).</summary>
    public string EncryptionKey { get; set; } = "";
    /// <summary>Optional HMAC key for emailIndex. Empty = plain SHA-256(lowercase email).</summary>
    public string EmailIndexKey { get; set; } = "";
}

/// <summary>Payload format (matches vcc_db):  v1.{iv b64}.{tag b64}.{cipher b64}  (AES-256-GCM).</summary>
public class FieldCrypto : IFieldCrypto
{
    private readonly byte[] _key;
    private readonly byte[]? _indexKey;

    public FieldCrypto(IOptions<SecurityOptions> opt)
    {
        _key = DeriveKey(opt.Value.EncryptionKey);
        _indexKey = string.IsNullOrWhiteSpace(opt.Value.EmailIndexKey) ? null : Encoding.UTF8.GetBytes(opt.Value.EmailIndexKey);
    }

    private static byte[] DeriveKey(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return SHA256.HashData(Encoding.UTF8.GetBytes("vcc-dev-key"));
        try { var b = Convert.FromBase64String(s); if (b.Length == 32) return b; } catch { }
        try { var b = Convert.FromHexString(s); if (b.Length == 32) return b; } catch { }
        return SHA256.HashData(Encoding.UTF8.GetBytes(s));
    }

    public string Encrypt(string plain)
    {
        var iv = RandomNumberGenerator.GetBytes(12);
        var data = Encoding.UTF8.GetBytes(plain);
        var cipher = new byte[data.Length];
        var tag = new byte[16];
        using var aes = new AesGcm(_key, 16);
        aes.Encrypt(iv, data, cipher, tag);
        return $"v1.{Convert.ToBase64String(iv)}.{Convert.ToBase64String(tag)}.{Convert.ToBase64String(cipher)}";
    }

    public string Decrypt(string payload)
    {
        try
        {
            var p = payload.Split('.');
            if (p.Length != 4 || p[0] != "v1") return "";
            var iv = Convert.FromBase64String(p[1]); var tag = Convert.FromBase64String(p[2]); var cipher = Convert.FromBase64String(p[3]);
            var plain = new byte[cipher.Length];
            using var aes = new AesGcm(_key, 16);
            aes.Decrypt(iv, cipher, tag, plain);
            return Encoding.UTF8.GetString(plain);
        }
        catch { return ""; }
    }

    private static string Norm(string email) => email.Trim().ToLowerInvariant();
    private static string Sha(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s))).ToLowerInvariant();
    private string Hmac(string s) => Convert.ToHexString(HMACSHA256.HashData(_indexKey!, Encoding.UTF8.GetBytes(s))).ToLowerInvariant();

    public string EmailIndex(string email) => _indexKey is null ? Sha(Norm(email)) : Hmac(Norm(email));
    public string[] EmailIndexCandidates(string email) { var n = Norm(email); return _indexKey is null ? new[] { Sha(n) } : new[] { Hmac(n), Sha(n) }; }
}

public class BcryptPasswordHasher : IPasswordHasher
{
    public string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password, 12);
    public bool Verify(string password, string hash) { try { return BCrypt.Net.BCrypt.Verify(password, hash); } catch { return false; } }
}

public class JwtTokenService(IOptions<JwtOptions> opt) : ITokenService
{
    public AuthResponse Create(string id, string name, string email, string role, bool isAdminAccount)
    {
        var o = opt.Value;
        var expires = DateTime.UtcNow.AddMinutes(o.ExpiryMinutes);
        var claims = new[]
        {
            new Claim("sub", id), new Claim("name", name), new Claim("email", email), new Claim("role", role),
            new Claim("typ", isAdminAccount ? "admin" : "customer")
        };
        var creds = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(o.Key)), SecurityAlgorithms.HmacSha256);
        var jwt = new JwtSecurityToken(o.Issuer, o.Audience, claims, expires: expires, signingCredentials: creds);
        return new AuthResponse { Token = new JwtSecurityTokenHandler().WriteToken(jwt), ExpiresAt = expires, Id = id, Name = name, Email = email, Role = role };
    }
}
