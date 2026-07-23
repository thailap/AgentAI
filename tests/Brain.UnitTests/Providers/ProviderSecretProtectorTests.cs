using System.Security.Cryptography;
using Brain.Infrastructure.Persistence;
using Xunit;

namespace Brain.UnitTests.Providers;

public sealed class ProviderSecretProtectorTests
{
    [Fact]
    public void RoundTripEncryptsAndDecryptsSecret()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var secret = string.Join("-", "gsk", "sensitive", "value");

        var encrypted = ProviderSecretProtector.Encrypt(secret, key);

        Assert.NotEqual(secret, System.Text.Encoding.UTF8.GetString(encrypted.Ciphertext));
        Assert.Equal(secret, ProviderSecretProtector.Decrypt(encrypted.Ciphertext, encrypted.Nonce, encrypted.Tag, key));
    }

    [Fact]
    public void WrongKeyCannotDecrypt()
    {
        var encrypted = ProviderSecretProtector.Encrypt("secret", RandomNumberGenerator.GetBytes(32));
        Assert.Throws<AuthenticationTagMismatchException>(() =>
            ProviderSecretProtector.Decrypt(encrypted.Ciphertext, encrypted.Nonce, encrypted.Tag, RandomNumberGenerator.GetBytes(32)));
    }
}
