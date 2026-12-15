using Forge.Core.Rules;

namespace Forge.Tests;

public class SecretScannerTests
{
    [Theory]
    [InlineData("private String password = \"uni2019admin\";", "Hard-coded credential")]
    [InlineData("db.password=\"s3cr3tValue\"", "Hard-coded credential")]
    [InlineData("api_key: 'abcd1234efgh'", "Hard-coded credential")]
    [InlineData("\"Server=db;User Id=sa;Password=Pa55word;\"", "Password in connection string")]
    [InlineData("aws = AKIAABCDEFGHIJKLMNOP", "AWS access key")]
    [InlineData("-----BEGIN RSA PRIVATE KEY-----", "Private key")]
    public void Scan_DetectsSecret(string line, string expectedRule)
    {
        var hits = SecretScanner.Scan(line);

        var hit = Assert.Single(hits);
        Assert.Equal(expectedRule, hit.Rule);
        Assert.Equal(1, hit.Line);
    }

    [Theory]
    [InlineData("var password = Environment.GetEnvironmentVariable(\"DB_PASSWORD\");")]
    [InlineData("<input type=\"password\" name=\"password\" />")]
    [InlineData("password = \"\"")]
    [InlineData("const label = 'Enter your password';")]
    public void Scan_IgnoresSafeLines(string line)
    {
        Assert.Empty(SecretScanner.Scan(line));
    }

    [Fact]
    public void Scan_ReportsCorrectLineNumber()
    {
        var content = "line one\nline two\ntoken = \"abcdef123\"\n";

        var hit = Assert.Single(SecretScanner.Scan(content));

        Assert.Equal(3, hit.Line);
    }
}

public class SqlConcatenationDetectorTests
{
    [Fact]
    public void FindLines_FlagsConcatenatedInsert()
    {
        var code = "db.execute(\"INSERT INTO books(title) VALUES('\" + title + \"')\");";

        Assert.Equal([1], SqlConcatenationDetector.FindLines(code));
    }

    [Fact]
    public void FindLines_IgnoresParameterizedQuery()
    {
        var code = "cmd.CommandText = \"SELECT * FROM users WHERE id = @id\";";

        Assert.Empty(SqlConcatenationDetector.FindLines(code));
    }
}
