using KeyView.Core.Models;
using KeyView.Core.Scanning;

namespace KeyView.Core.Tests;

public class KeyClassifierTests
{
    [Theory]
    [InlineData("OPENAI_API_KEY")]
    [InlineData("ANTHROPIC_AUTH_TOKEN")]
    [InlineData("INOT_MCP_TOKEN")]
    [InlineData("STRIPE_SECRET_KEY")]
    [InlineData("HF_TOKEN")]
    [InlineData("GITHUB_TOKEN")]
    [InlineData("AWS_SECRET_ACCESS_KEY")]
    [InlineData("MY_SERVICE_PASSWORD")]
    [InlineData("GOOGLE_APPLICATION_CREDENTIALS")]
    public void Secret_names_are_detected(string name) => Assert.True(KeyClassifier.IsSecretName(name));

    [Theory]
    [InlineData("PATH")]
    [InlineData("GH_PAGER")]
    [InlineData("OPENCODE")]
    [InlineData("OPENCODE_SESSION_ID")]
    [InlineData("OPENCODE_CLIENT")]
    [InlineData("OPENCODE_TERMINAL")]
    [InlineData("SSH_PUBLIC_KEY")]
    [InlineData("SSH_KEY_PATH")]
    [InlineData("PWD")]
    [InlineData("SSH_AUTH_SOCK")]
    [InlineData("USERPROFILE")]
    [InlineData("TEMP")]
    public void Non_secret_names_are_ignored(string name) => Assert.False(KeyClassifier.IsSecretName(name));

    [Theory]
    [InlineData("OPENAI_API_KEY", KeyCategory.Ai)]
    [InlineData("GEMINI_API_KEY", KeyCategory.Ai)]
    [InlineData("DEEPSEEK_API_KEY", KeyCategory.Ai)]
    [InlineData("AWS_ACCESS_KEY_ID", KeyCategory.Cloud)]
    [InlineData("GOOGLE_APPLICATION_CREDENTIALS", KeyCategory.Cloud)]
    [InlineData("STRIPE_SECRET_KEY", KeyCategory.Payments)]
    [InlineData("SLACK_BOT_TOKEN", KeyCategory.Messaging)]
    [InlineData("GITHUB_TOKEN", KeyCategory.DevOps)]
    [InlineData("VERCEL_TOKEN", KeyCategory.DevOps)]
    [InlineData("INOT_MCP_TOKEN", KeyCategory.Environment)]
    [InlineData("DATABASE_URL", KeyCategory.Database)]
    [InlineData("POSTGRES_PASSWORD", KeyCategory.Database)]
    [InlineData("REDIS_URL", KeyCategory.Database)]
    public void Categories_are_assigned(string name, KeyCategory expected) => Assert.Equal(expected, KeyClassifier.Categorize(name));

    [Fact]
    public void Ai_providers_are_named()
    {
        Assert.True(KeyClassifier.TryGetAiProvider("OPENAI_API_KEY", out var provider));
        Assert.Equal("OpenAI", provider);
        Assert.False(KeyClassifier.TryGetAiProvider("STRIPE_SECRET_KEY", out _));
    }
}
