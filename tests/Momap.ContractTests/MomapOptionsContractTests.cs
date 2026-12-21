using Momap.Api.Configuration;

namespace Momap.ContractTests;

public sealed class MomapOptionsContractTests
{
    [Theory]
    [InlineData("http://localhost:4200")]
    [InlineData("https://momap.example")]
    public void Allowed_origin_accepts_only_absolute_http_origins(string origin)
    {
        Assert.True(MomapOptions.IsValidOrigin(origin));
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://momap.example/path")]
    [InlineData("https://user@momap.example")]
    [InlineData("https://momap.example?token=secret")]
    [InlineData("")]
    public void Allowed_origin_rejects_non_origin_urls(string origin)
    {
        Assert.False(MomapOptions.IsValidOrigin(origin));
    }
}
