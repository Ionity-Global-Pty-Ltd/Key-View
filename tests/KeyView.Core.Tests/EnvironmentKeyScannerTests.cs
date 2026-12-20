using KeyView.Core.Models;
using KeyView.Core.Scanning;

namespace KeyView.Core.Tests;

public class EnvironmentKeyScannerTests
{
    private static FakeScanEnvironment BuildEnv()
    {
        var env = new FakeScanEnvironment();
        env.Env[KeyScopeRef.User]["OPENAI_API_KEY"] = "sk-user-1234567890";
        env.Env[KeyScopeRef.User]["INOT_MCP_TOKEN"] = "mcp-token-value-abcdef";
        env.Env[KeyScopeRef.Machine]["AWS_ACCESS_KEY_ID"] = "AKIAEXAMPLEKEY";
        env.Env[KeyScopeRef.Session]["OPENAI_API_KEY"] = "sk-session-shadowed";
        env.Env[KeyScopeRef.Session]["SESSION_ONLY_TOKEN"] = "session-secret";
        env.Env[KeyScopeRef.User]["EMPTY_API_KEY"] = "   ";
        env.Env[KeyScopeRef.Session]["GH_PAGER"] = "cat";
        env.Env[KeyScopeRef.Session]["OPENCODE_SESSION_ID"] = "ses_0123456789abcdefghijklmnopqrstuvwxyz";
        return env;
    }

    [Fact]
    public void Finds_active_keys_across_scopes()
    {
        var findings = new EnvironmentKeyScanner(BuildEnv()).Scan();

        Assert.Equal(4, findings.Count);
        var names = findings.Select(f => f.Name).ToList();
        Assert.Contains("OPENAI_API_KEY", names);
        Assert.Contains("INOT_MCP_TOKEN", names);
        Assert.Contains("AWS_ACCESS_KEY_ID", names);
        Assert.Contains("SESSION_ONLY_TOKEN", names);
        Assert.DoesNotContain("EMPTY_API_KEY", names);
        Assert.DoesNotContain("GH_PAGER", names);
        Assert.DoesNotContain("OPENCODE_SESSION_ID", names);
    }

    [Fact]
    public void User_scope_wins_over_session_and_ai_keys_sort_first()
    {
        var findings = new EnvironmentKeyScanner(BuildEnv()).Scan();

        var openAi = findings.Single(f => f.Name == "OPENAI_API_KEY");
        Assert.Equal(KeyScope.User, openAi.Scope);
        Assert.Equal(EnvironmentKeyScanner.UserSource, openAi.Source);
        Assert.Equal(KeyCategory.Ai, openAi.Category);
        Assert.Equal("OpenAI", openAi.Provider);
        Assert.Equal("sk-user-1234567890".Length, openAi.ValueLength);
        Assert.Equal(KeyCategory.Ai, findings[0].Category);

        var aws = findings.Single(f => f.Name == "AWS_ACCESS_KEY_ID");
        Assert.Equal(KeyScope.Machine, aws.Scope);
        Assert.Equal(KeyCategory.Cloud, aws.Category);

        var session = findings.Single(f => f.Name == "SESSION_ONLY_TOKEN");
        Assert.Equal(KeyScope.Session, session.Scope);
        Assert.Equal(EnvironmentKeyScanner.SessionSource, session.Source);
        Assert.Equal(KeyCategory.Environment, session.Category);
    }

    [Fact]
    public void Findings_never_contain_secret_values()
    {
        var findings = new EnvironmentKeyScanner(BuildEnv()).Scan();
        var serialized = System.Text.Json.JsonSerializer.Serialize(findings);

        Assert.DoesNotContain("sk-user-1234567890", serialized);
        Assert.DoesNotContain("mcp-token-value-abcdef", serialized);
        Assert.DoesNotContain("AKIAEXAMPLEKEY", serialized);
        Assert.DoesNotContain("session-secret", serialized);

        var token = findings.Single(f => f.Name == "INOT_MCP_TOKEN");
        Assert.Equal(8, token.Fingerprint.Length);
        Assert.Equal(EnvironmentKeyScanner.Fingerprint("mcp-token-value-abcdef"), token.Fingerprint);
        Assert.NotEqual(EnvironmentKeyScanner.Fingerprint("other"), token.Fingerprint);
    }

    [Fact]
    public void Empty_environment_yields_nothing()
    {
        var findings = new EnvironmentKeyScanner(new FakeScanEnvironment()).Scan();
        Assert.Empty(findings);
    }
}
