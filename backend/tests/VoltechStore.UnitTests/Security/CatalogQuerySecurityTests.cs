using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using VoltechStore.Infrastructure.Persistence;

namespace VoltechStore.UnitTests.Security;

public sealed class CatalogQuerySecurityTests
{
    [Theory]
    [InlineData("O'Reilly", "%O'Reilly%")]
    [InlineData("100%_\\", "%100\\%\\_\\\\%")]
    public void PostgreSqlSearchUsesABoundParameterAndEscapesLikeWildcards(string input, string escaped)
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=127.0.0.1;Database=unused_security_test")
            .UseSnakeCaseNamingConvention().Options);
        var sql = new PostgresProductTextSearch().Apply(db.Products, input).ToQueryString();
        var lines = sql.Split('\n');
        var parameters = lines.Where(line => line.StartsWith("-- @", StringComparison.Ordinal))
            .Select(line => line[3..].Split('=', 2))
            .ToDictionary(pair => pair[0], pair => pair[1].TrimEnd());
        var body = string.Join('\n', lines.Where(line => !line.StartsWith("--", StringComparison.Ordinal)));
        var predicates = Regex.Matches(body, @"ILIKE\s+(@\w+)\s+ESCAPE");

        Assert.Equal(2, predicates.Count);
        Assert.All(predicates, predicate =>
            Assert.Equal($"'{escaped}'", parameters[predicate.Groups[1].Value]));
        Assert.DoesNotContain(input, body);
    }
}
