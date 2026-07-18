using System.Security.Cryptography;
namespace Brain.Infrastructure.Auth; public static class ApiKeyHasher { public static string Hash(string secret)=>Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(secret,RandomNumberGenerator.GetBytes(16),100000,HashAlgorithmName.SHA256,32)); }
