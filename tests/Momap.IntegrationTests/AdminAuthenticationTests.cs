using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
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
    public async Task Admin_auth_requires_mfa_and_revocation_invalidates_the_session()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
        var (userId, email) = await CreateAdminAsync(factory, mfaEnabled: false);

        var anonymousResponse = await client.GetAsync("/api/admin/session");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);

        await LoginWithPasswordAsync(client, email);
        var withoutMfaResponse = await client.GetAsync("/api/admin/session");
        Assert.Equal(HttpStatusCode.Forbidden, withoutMfaResponse.StatusCode);

        var setupResponse = await PostWithAntiforgeryAsync(client, "/api/admin/auth/mfa/setup", new { });
        Assert.Equal(HttpStatusCode.OK, setupResponse.StatusCode);
        var setup = await setupResponse.Content.ReadFromJsonAsync<AuthenticatorSetupResponse>()
            ?? throw new InvalidOperationException("The MFA setup endpoint did not return a key.");
        await using var scope = factory.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<MomapUser>>();
        var user = await userManager.FindByIdAsync(userId.ToString())
            ?? throw new InvalidOperationException("The test admin account was not found.");
        var setupToken = GenerateTotpCode(setup.SharedKey);
        var enableResponse = await PostWithAntiforgeryAsync(
            client,
            "/api/admin/auth/mfa/enable",
            new AdminMfaEnableRequest(setupToken));
        Assert.True(
            enableResponse.StatusCode == HttpStatusCode.NoContent,
            $"MFA enable failed with {enableResponse.StatusCode}: {await enableResponse.Content.ReadAsStringAsync()}");

        var logoutResponse = await PostWithAntiforgeryAsync(client, "/api/admin/auth/logout", new { });
        Assert.Equal(HttpStatusCode.NoContent, logoutResponse.StatusCode);

        await LoginWithPasswordAsync(client, email, HttpStatusCode.Accepted);
        var authenticatorKey = await userManager.GetAuthenticatorKeyAsync(user)
            ?? throw new InvalidOperationException("The test admin authenticator key was not found.");
        var loginToken = GenerateTotpCode(authenticatorKey);
        var totpResponse = await PostWithAntiforgeryAsync(
            client,
            "/api/admin/auth/totp",
            new AdminTotpRequest(loginToken));
        Assert.Equal(HttpStatusCode.OK, totpResponse.StatusCode);

        var sessions = await client.GetFromJsonAsync<List<AdminSessionResponse>>("/api/admin/sessions");
        var currentSession = Assert.Single(sessions!, session => !session.Revoked);
        var revokeResponse = await PostWithAntiforgeryAsync(
            client,
            $"/api/admin/sessions/{currentSession.Id}/revoke",
            new { });
        Assert.Equal(HttpStatusCode.NoContent, revokeResponse.StatusCode);

        var revokedSessionResponse = await client.GetAsync("/api/admin/session");
        Assert.Equal(HttpStatusCode.Unauthorized, revokedSessionResponse.StatusCode);
    }

    [Fact]
    public async Task Organization_access_requires_an_active_owner_or_admin_membership()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
        var (userId, email) = await CreateAdminAsync(factory, mfaEnabled: true);
        var organizationId = Guid.NewGuid();

        await AuthenticateWithTotpAsync(factory, client, email);

        var denied = await client.GetAsync($"/api/admin/organizations/{organizationId}/access");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        await using (var context = new MomapDbContext(fixture.Options))
        {
            context.Organizations.Add(new Organization
            {
                Id = organizationId,
                Name = "Synthetic admin test organization",
                Kind = "nonprofit",
                Status = "active",
                CreatedAt = DateTimeOffset.UtcNow
            });
            context.Memberships.Add(new Membership
            {
                UserId = userId,
                OrganizationId = organizationId,
                Role = "owner",
                Status = "active"
            });
            await context.SaveChangesAsync();
        }

        var allowed = await client.GetAsync($"/api/admin/organizations/{organizationId}/access");
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }

    [Fact]
    public async Task Source_policy_changes_require_reapproval_and_are_audited()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
        var (_, email) = await CreateAdminAsync(factory, mfaEnabled: true);
        await AuthenticateWithTotpAsync(factory, client, email);

        var sourceId = Guid.NewGuid();
        await using (var context = new MomapDbContext(fixture.Options))
        {
            context.DataSources.Add(new DataSource
            {
                Id = sourceId,
                Name = "Synthetic admin source",
                OriginUrl = "https://events.example.test/feed",
                AdapterType = "rss",
                AccessMethod = "https",
                ApprovalStatus = "draft",
                RequestBudget = 0,
                MonthlyCostCap = 0,
                Enabled = false,
                Owner = "Synthetic test owner"
            });
            await context.SaveChangesAsync();
        }

        var cannotApprove = await PostWithAntiforgeryAsync(
            client,
            $"/api/admin/sources/{sourceId}/approve",
            new { });
        Assert.Equal(HttpStatusCode.Conflict, cannotApprove.StatusCode);

        var policyRequest = new UpdateDataSourcePolicyRequest(
            "rss",
            "https",
            "Owner-authorized fixture testing",
            "https://creativecommons.org/licenses/by/4.0/",
            "Synthetic test attribution",
            "allowed",
            10,
            0,
            "Synthetic test owner");
        var update = await PutWithAntiforgeryAsync(
            client,
            $"/api/admin/sources/{sourceId}/policy",
            policyRequest);
        Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);

        var approve = await PostWithAntiforgeryAsync(
            client,
            $"/api/admin/sources/{sourceId}/approve",
            new { });
        Assert.Equal(HttpStatusCode.NoContent, approve.StatusCode);
        var enable = await PutWithAntiforgeryAsync(
            client,
            $"/api/admin/sources/{sourceId}/enabled",
            new SetDataSourceEnabledRequest(true));
        Assert.Equal(HttpStatusCode.NoContent, enable.StatusCode);

        await using var verify = new MomapDbContext(fixture.Options);
        var source = await verify.DataSources.SingleAsync(item => item.Id == sourceId);
        Assert.Equal("approved", source.ApprovalStatus);
        Assert.True(source.Enabled);
        Assert.NotNull(source.ReviewedAt);
        Assert.Equal(
            3,
            await verify.AuditLogs.CountAsync(item =>
                item.EntityId == sourceId &&
                item.Action.StartsWith("data_source_")));
    }

    private PostgisApiFactory CreateFactory() => new(fixture.ConnectionString);

    private static async Task<(Guid UserId, string Email)> CreateAdminAsync(
        PostgisApiFactory factory,
        bool mfaEnabled)
    {
        var email = $"admin-{Guid.NewGuid():N}@example.test";
        await using var scope = factory.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<MomapUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        if (!await roleManager.RoleExistsAsync("system_admin"))
        {
            var roleResult = await roleManager.CreateAsync(new IdentityRole<Guid>("system_admin"));
            Assert.True(roleResult.Succeeded, string.Join(", ", roleResult.Errors.Select(error => error.Code)));
        }

        var user = new MomapUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            Status = "active",
            CreatedAt = DateTimeOffset.UtcNow,
            TwoFactorEnabled = mfaEnabled,
            MfaConfiguredAt = mfaEnabled ? DateTimeOffset.UtcNow : null
        };
        var createResult = await userManager.CreateAsync(user, AdminPassword);
        Assert.True(createResult.Succeeded, string.Join(", ", createResult.Errors.Select(error => error.Code)));
        var roleAssignment = await userManager.AddToRoleAsync(user, "system_admin");
        Assert.True(roleAssignment.Succeeded, string.Join(", ", roleAssignment.Errors.Select(error => error.Code)));

        if (mfaEnabled)
        {
            var keyResult = await userManager.ResetAuthenticatorKeyAsync(user);
            Assert.True(keyResult.Succeeded, string.Join(", ", keyResult.Errors.Select(error => error.Code)));
        }

        return (user.Id, email);
    }

    private async Task AuthenticateWithTotpAsync(
        PostgisApiFactory factory,
        HttpClient client,
        string email)
    {
        await LoginWithPasswordAsync(client, email, HttpStatusCode.Accepted);
        await using var scope = factory.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<MomapUser>>();
        var user = await userManager.FindByEmailAsync(email)
            ?? throw new InvalidOperationException("The test admin account was not found.");
        var sharedKey = await userManager.GetAuthenticatorKeyAsync(user)
            ?? throw new InvalidOperationException("The test admin authenticator key was not found.");
        var code = GenerateTotpCode(sharedKey);
        var response = await PostWithAntiforgeryAsync(
            client,
            "/api/admin/auth/totp",
            new AdminTotpRequest(code));
        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            $"TOTP verification failed with {response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
    }

    private static string GenerateTotpCode(string sharedKey)
    {
        while (30 - DateTimeOffset.UtcNow.ToUnixTimeSeconds() % 30 < 5)
        {
            Thread.Sleep(TimeSpan.FromMilliseconds(250));
        }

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
        return (binary % 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static byte[] DecodeBase32(string value)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bytes = new List<byte>();
        var buffer = 0;
        var bits = 0;
        foreach (var character in value.TrimEnd('='))
        {
            buffer = (buffer << 5) | alphabet.IndexOf(character, StringComparison.Ordinal);
            bits += 5;
            if (bits >= 8)
            {
                bits -= 8;
                bytes.Add((byte)(buffer >> bits));
                buffer &= (1 << bits) - 1;
            }
        }

        return bytes.ToArray();
    }

    private static async Task LoginWithPasswordAsync(
        HttpClient client,
        string email,
        HttpStatusCode expectedStatus = HttpStatusCode.OK)
    {
        var response = await PostWithAntiforgeryAsync(
            client,
            "/api/admin/auth/login",
            new AdminLoginRequest(email, AdminPassword));
        Assert.Equal(expectedStatus, response.StatusCode);
    }

    private static async Task<HttpResponseMessage> PostWithAntiforgeryAsync<TRequest>(
        HttpClient client,
        string path,
        TRequest request) =>
        await SendWithAntiforgeryAsync(HttpMethod.Post, client, path, request);

    private static async Task<HttpResponseMessage> PutWithAntiforgeryAsync<TRequest>(
        HttpClient client,
        string path,
        TRequest request) =>
        await SendWithAntiforgeryAsync(HttpMethod.Put, client, path, request);

    private static async Task<HttpResponseMessage> SendWithAntiforgeryAsync<TRequest>(
        HttpMethod method,
        HttpClient client,
        string path,
        TRequest request)
    {
        var token = await client.GetFromJsonAsync<AntiforgeryTokenResponse>("/api/admin/auth/antiforgery")
            ?? throw new InvalidOperationException("The antiforgery endpoint did not return a token.");
        client.DefaultRequestHeaders.Remove("X-Momap-CSRF");
        client.DefaultRequestHeaders.Add("X-Momap-CSRF", token.RequestToken);
        using var message = new HttpRequestMessage(method, path)
        {
            Content = JsonContent.Create(request)
        };
        return await client.SendAsync(message);
    }

    private sealed record AdminSessionResponse(Guid Id, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt, bool Revoked);
}
