using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Momap.Api.Endpoints;
using Momap.Infrastructure.Persistence;
using Momap.Infrastructure.Persistence.Entities;

namespace Momap.IntegrationTests;

[Collection("PostGIS")]
public sealed class AdminAuthenticationTests(PostgisDatabaseFixture fixture)
{
    private const string AdminPassword = "Very-Strong!Password-2026";

    [Fact]
    public async Task Anonymous_admin_session_and_cross_organization_access_are_denied()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });

        using var session = await client.GetAsync("/api/admin/session");
        Assert.Equal(HttpStatusCode.Unauthorized, session.StatusCode);

        var (_, email) = await CreateAdminAsync(factory, mfaEnabled: true);
        await AuthenticateWithTotpAsync(factory, client, email);

        var organizationId = Guid.NewGuid();
        using var denied = await client.GetAsync($"/api/admin/organizations/{organizationId}/access");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        await using (var context = new MomapDbContext(fixture.Options))
        {
            context.Organizations.Add(new Organization
            {
                Id = organizationId,
                Name = "Synthetic organization",
                Kind = "partner",
                Status = "active",
                CreatedAt = DateTimeOffset.UtcNow
            });
            context.Memberships.Add(new Membership
            {
                UserId = (await CreateIdentityLookupAsync(factory, email)).Id,
                OrganizationId = organizationId,
                Role = "owner",
                Status = "active"
            });
            await context.SaveChangesAsync();
        }

        using var allowed = await client.GetAsync($"/api/admin/organizations/{organizationId}/access");
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }

    [Fact]
    public async Task Admin_login_without_antiforgery_is_rejected()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
        using var response = await client.PostAsJsonAsync(
            "/api/admin/auth/login",
            new AdminLoginRequest("nobody@example.test", "invalid"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Revocation_invalidates_the_current_session()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
        var (userId, email) = await CreateAdminAsync(factory, mfaEnabled: true);
        await AuthenticateWithTotpAsync(factory, client, email);

        var sessions = await GetWithAntiforgeryAsync<List<AdminSessionResponse>>(client, "/api/admin/sessions");
        var current = Assert.Single(sessions!, item => !item.Revoked);

        using var revoke = await PostWithAntiforgeryAsync(
            client,
            $"/api/admin/sessions/{current.Id}/revoke",
            new { });
        Assert.Equal(HttpStatusCode.NoContent, revoke.StatusCode);

        using var revoked = await client.GetAsync("/api/admin/session");
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
        Assert.NotEqual(Guid.Empty, userId);
    }

    [Fact]
    public async Task Recovery_code_sign_in_is_accepted_once()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
        var (_, email) = await CreateAdminAsync(factory, mfaEnabled: true);
        await AuthenticateWithTotpAsync(factory, client, email);

        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<MomapUser>>();
        var user = await users.FindByEmailAsync(email)
            ?? throw new InvalidOperationException("User not found.");
        var recoveryCodes = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 1);
        var recoveryCode = Assert.Single(recoveryCodes!);

        using var logout = await PostWithAntiforgeryAsync(client, "/api/admin/auth/logout", new { });
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        using var login = await PostWithAntiforgeryAsync(
            client,
            "/api/admin/auth/login",
            new AdminLoginRequest(email, AdminPassword));
        Assert.Equal(HttpStatusCode.Accepted, login.StatusCode);

        using var recovered = await PostWithAntiforgeryAsync(
            client,
            "/api/admin/auth/recovery",
            new AdminRecoveryRequest(recoveryCode));
        Assert.Equal(HttpStatusCode.OK, recovered.StatusCode);

        using var session = await client.GetAsync("/api/admin/session");
        Assert.Equal(HttpStatusCode.OK, session.StatusCode);

        using var replayLogin = await PostWithAntiforgeryAsync(
            client,
            "/api/admin/auth/login",
            new AdminLoginRequest(email, AdminPassword));
        Assert.Equal(HttpStatusCode.Accepted, replayLogin.StatusCode);
        using var replay = await PostWithAntiforgeryAsync(
            client,
            "/api/admin/auth/recovery",
            new AdminRecoveryRequest(recoveryCode));
        Assert.True(
            replay.StatusCode == HttpStatusCode.Unauthorized ||
            replay.StatusCode == HttpStatusCode.BadRequest ||
            replay.StatusCode == HttpStatusCode.TooManyRequests,
            $"Recovery replay returned {(int)replay.StatusCode}.");
    }

    [Fact]
    public async Task Source_policy_must_be_completed_before_approval_and_enablement()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
        await using var context = new MomapDbContext(fixture.Options);
        var sourceId = Guid.NewGuid();
        context.DataSources.Add(new DataSource
        {
            Id = sourceId,
            Name = "Synthetic source",
            OriginUrl = "https://events.example.test/feed",
            AdapterType = "rss",
            AccessMethod = "https",
            ApprovalStatus = "draft",
            RequestBudget = 0,
            MonthlyCostCap = 0,
            Enabled = false,
            Owner = "Synthetic owner"
        });
        await context.SaveChangesAsync();

        var (_, adminEmail) = await CreateAdminAsync(factory, mfaEnabled: true);
        await AuthenticateWithTotpAsync(factory, client, adminEmail);

        using var cannotApprove = await PostWithAntiforgeryAsync(client, $"/api/admin/sources/{sourceId}/approve", new { });
        Assert.Equal(HttpStatusCode.Conflict, cannotApprove.StatusCode);

        var policy = new UpdateDataSourcePolicyRequest(
            "rss",
            "https",
            "Owner-authorized fixture testing",
            "https://creativecommons.org/licenses/by/4.0/",
            "Synthetic attribution",
            "allowed",
            10,
            0,
            "Synthetic owner");
        using var updated = await PutWithAntiforgeryAsync(client, $"/api/admin/sources/{sourceId}/policy", policy);
        Assert.Equal(HttpStatusCode.NoContent, updated.StatusCode);

        using var approved = await PostWithAntiforgeryAsync(client, $"/api/admin/sources/{sourceId}/approve", new { });
        Assert.Equal(HttpStatusCode.NoContent, approved.StatusCode);

        using var enabled = await PutWithAntiforgeryAsync(
            client,
            $"/api/admin/sources/{sourceId}/enabled",
            new SetDataSourceEnabledRequest(true));
        Assert.Equal(HttpStatusCode.NoContent, enabled.StatusCode);

        await using var cleanup = new MomapDbContext(fixture.Options);
        var auditLogs = cleanup.AuditLogs
            .Where(item => item.EntityId == sourceId)
            .ToList();
        cleanup.AuditLogs.RemoveRange(auditLogs);
        cleanup.DataSources.Remove(
            cleanup.DataSources.Single(item => item.Id == sourceId));
        await cleanup.SaveChangesAsync();
    }

    private PostgisApiFactory CreateFactory() => new(fixture.ConnectionString);

    private async Task<(Guid Id, string Email)> CreateAdminAsync(
        PostgisApiFactory factory,
        bool mfaEnabled)
    {
        var email = $"admin-{Guid.NewGuid():N}@example.test";
        await using var scope = factory.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<MomapUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        if (!await roleManager.RoleExistsAsync("system_admin"))
        {
            var role = await roleManager.CreateAsync(new IdentityRole<Guid>("system_admin"));
            Assert.True(role.Succeeded, string.Join(", ", role.Errors.Select(error => error.Code)));
        }
        var user = new MomapUser
        {
            UserName = email,
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            NormalizedUserName = email.ToUpperInvariant(),
            EmailConfirmed = true,
            Status = "active",
            CreatedAt = DateTimeOffset.UtcNow,
            TwoFactorEnabled = mfaEnabled,
            MfaConfiguredAt = mfaEnabled ? DateTimeOffset.UtcNow : null
        };
        var created = await userManager.CreateAsync(user, AdminPassword);
        Assert.True(created.Succeeded, string.Join(", ", created.Errors.Select(error => error.Code)));
        var assigned = await userManager.AddToRoleAsync(user, "system_admin");
        Assert.True(assigned.Succeeded);
        if (mfaEnabled)
        {
            var key = await userManager.ResetAuthenticatorKeyAsync(user);
            Assert.True(key.Succeeded);
        }
        return (user.Id, email);
    }

    private async Task<MomapUser> CreateIdentityLookupAsync(PostgisApiFactory factory, string email)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<MomapUser>>();
        return await users.FindByEmailAsync(email) ?? throw new InvalidOperationException("User not found.");
    }

    private async Task AuthenticateWithTotpAsync(
        PostgisApiFactory factory,
        HttpClient client,
        string email)
    {
        using var login = await PostWithAntiforgeryAsync(
            client,
            "/api/admin/auth/login",
            new AdminLoginRequest(email, AdminPassword));
        Assert.Equal(HttpStatusCode.Accepted, login.StatusCode);

        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<MomapUser>>();
        var user = await users.FindByEmailAsync(email)
            ?? throw new InvalidOperationException("User not found.");
        var key = await users.GetAuthenticatorKeyAsync(user)
            ?? throw new InvalidOperationException("Authenticator key not found.");
        using var totp = await PostWithAntiforgeryAsync(
            client,
            "/api/admin/auth/totp",
            new AdminTotpRequest(GenerateTotpCode(key)));
        Assert.Equal(HttpStatusCode.OK, totp.StatusCode);
    }

    private static string GenerateTotpCode(string sharedKey)
    {
        while (30 - DateTimeOffset.UtcNow.ToUnixTimeSeconds() % 30 < 5)
            Thread.Sleep(250);
        var key = DecodeBase32(sharedKey);
        var counter = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30;
        var counterBytes = BitConverter.GetBytes(System.Net.IPAddress.HostToNetworkOrder(counter));
        var hash = HMACSHA1.HashData(key, counterBytes);
        var offset = hash[^1] & 0x0f;
        var binary =
            ((hash[offset] & 0x7f) << 24) |
            ((hash[offset + 1] & 0xff) << 16) |
            ((hash[offset + 2] & 0xff) << 8) |
            (hash[offset + 3] & 0xff);
        return (binary % 1_000_000).ToString("D6");
    }

    private static byte[] DecodeBase32(string value)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bytes = new List<byte>();
        var buffer = 0;
        var bits = 0;
        foreach (var character in value.TrimEnd('='))
        {
            buffer = (buffer << 5) | alphabet.IndexOf(character);
            bits += 5;
            if (bits >= 8)
            {
                bytes.Add((byte)(buffer >> (bits - 8)));
                buffer &= (1 << (bits - 8)) - 1;
                bits -= 8;
            }
        }
        return bytes.ToArray();
    }

    private static async Task<T?> GetWithAntiforgeryAsync<T>(HttpClient client, string path)
    {
        var token = await client.GetFromJsonAsync<AntiforgeryTokenResponse>("/api/admin/auth/antiforgery");
        client.DefaultRequestHeaders.Remove("X-Momap-CSRF");
        client.DefaultRequestHeaders.Add("X-Momap-CSRF", token!.RequestToken);
        return await client.GetFromJsonAsync<T>(path);
    }

    private static Task<HttpResponseMessage> PostWithAntiforgeryAsync<T>(
        HttpClient client,
        string path,
        T body) =>
        SendWithAntiforgeryAsync(HttpMethod.Post, client, path, body);

    private static Task<HttpResponseMessage> PutWithAntiforgeryAsync<T>(
        HttpClient client,
        string path,
        T body) =>
        SendWithAntiforgeryAsync(HttpMethod.Put, client, path, body);

    private static async Task<HttpResponseMessage> SendWithAntiforgeryAsync<T>(
        HttpMethod method,
        HttpClient client,
        string path,
        T body)
    {
        var token = await client.GetFromJsonAsync<AntiforgeryTokenResponse>("/api/admin/auth/antiforgery");
        client.DefaultRequestHeaders.Remove("X-Momap-CSRF");
        client.DefaultRequestHeaders.Add("X-Momap-CSRF", token!.RequestToken);
        using var message = new HttpRequestMessage(method, path)
        {
            Content = JsonContent.Create(body)
        };
        return await client.SendAsync(message);
    }
}
