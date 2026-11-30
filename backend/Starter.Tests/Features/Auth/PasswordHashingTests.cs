using System.Diagnostics;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Xunit.Abstractions;

namespace Starter.Tests.Features.Auth;

/// <summary>Övning 1: varför en vanlig hash inte räcker för lösenord.</summary>
public sealed class PasswordHashingTests(ITestOutputHelper output)
{
    private const string Password = "password123";

    [Fact]
    public void Sha256_gives_the_same_hash_for_the_same_password()
    {
        // Arrange + Act: hasha samma lösenord två gånger
        var hash1 = Sha256Hex(Password);
        var hash2 = Sha256Hex(Password);

        output.WriteLine($"SHA-256 #1: {hash1}");
        output.WriteLine($"SHA-256 #2: {hash2}");

        // Assert: ingen slump, alltså samma resultat varje gång
        Assert.Equal(hash1, hash2);
    }

    [Fact]
    public void PasswordHasher_gives_a_different_hash_each_time()
    {
        // Arrange + Act: hasha samma lösenord två gånger
        var hash1 = new PasswordHasher<object>().HashPassword(null!, Password);
        var hash2 = new PasswordHasher<object>().HashPassword(null!, Password);

        output.WriteLine($"Identity #1: {hash1}");
        output.WriteLine($"Identity #2: {hash2}");

        // Assert ska ge olika hashar
        Assert.NotEqual(hash1, hash2);
    }

    [Fact]
    public void PasswordHasher_verifies_both_different_hashes()
    {
        // Arrange: en hasher och två olika hashar av samma lösenord
        var hasher = new PasswordHasher<object>();
        var hash1 = hasher.HashPassword(null!, Password);
        var hash2 = hasher.HashPassword(null!, Password);

        // Act: kontrollera lösenordet mot båda hasharna
        var result1 = hasher.VerifyHashedPassword(null!, hash1, Password);
        var result2 = hasher.VerifyHashedPassword(null!, hash2, Password);
        var wrong = hasher.VerifyHashedPassword(null!, hash1, "fel-losenord");

        // Assert: rätt lösenord godkänns mot båda, fel lösenord nekas
        Assert.Equal(PasswordVerificationResult.Success, result1);
        Assert.Equal(PasswordVerificationResult.Success, result2);
        Assert.Equal(PasswordVerificationResult.Failed, wrong);
    }

    [Fact]
    public void PasswordHasher_is_much_slower_than_sha256()
    {
        // Mätt med 10 000 lokalt (se README): SHA-256 9 ms, Identity ca 6 minuter.
        // Sänkt till 100 för att inte göra testsviten och CI långsamma.
        const int Iterations = 100;
        var hasher = new PasswordHasher<object>();

        // Mät SHA-256
        var sw = Stopwatch.StartNew();
        for (var i = 0; i < Iterations; i++)
        {
            Sha256Hex(Password);
        }
        sw.Stop();
        output.WriteLine($"SHA-256:  {Iterations} st på {sw.ElapsedMilliseconds} ms");

        // Mät Identity: samma mönster, men anropa hasher.HashPassword(null!, Password)
        sw.Restart();
        for (var i = 0; i < Iterations; i++)
        {
            hasher.HashPassword(null!, Password);
        }
        sw.Stop();
        output.WriteLine($"Identity: {Iterations} st på {sw.ElapsedMilliseconds} ms");
    }

    private static string Sha256Hex(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
