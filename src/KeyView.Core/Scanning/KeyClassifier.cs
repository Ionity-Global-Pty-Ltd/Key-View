using System.Text.RegularExpressions;
using KeyView.Core.Models;

namespace KeyView.Core.Scanning;

/// <summary>
/// Classifies environment variable names into active-key categories.
/// Pure, deterministic and unit-testable — no machine access here.
/// </summary>
public static partial class KeyClassifier
{
    /// <summary>Well-known AI provider API key variables → provider display name.</summary>
    private static readonly Dictionary<string, string> KnownAiKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["OPENAI_API_KEY"] = "OpenAI",
        ["AZURE_OPENAI_API_KEY"] = "Azure OpenAI",
        ["ANTHROPIC_API_KEY"] = "Anthropic",
        ["ANTHROPIC_AUTH_TOKEN"] = "Anthropic",
        ["GEMINI_API_KEY"] = "Google Gemini",
        ["GOOGLE_API_KEY"] = "Google AI",
        ["GOOGLE_GENAI_API_KEY"] = "Google Gemini",
        ["DEEPSEEK_API_KEY"] = "DeepSeek",
        ["OPENROUTER_API_KEY"] = "OpenRouter",
        ["GROQ_API_KEY"] = "Groq",
        ["MISTRAL_API_KEY"] = "Mistral AI",
        ["COHERE_API_KEY"] = "Cohere",
        ["PERPLEXITY_API_KEY"] = "Perplexity",
        ["XAI_API_KEY"] = "xAI",
        ["TOGETHER_API_KEY"] = "Together AI",
        ["FIREWORKS_API_KEY"] = "Fireworks AI",
        ["REPLICATE_API_TOKEN"] = "Replicate",
        ["HUGGINGFACE_HUB_TOKEN"] = "Hugging Face",
        ["HF_TOKEN"] = "Hugging Face",
        ["VOYAGE_API_KEY"] = "Voyage AI",
        ["CEREBRAS_API_KEY"] = "Cerebras",
        ["DEEPINFRA_API_KEY"] = "DeepInfra",
        ["SAMBANOVA_API_KEY"] = "SambaNova",
        ["AI21_API_KEY"] = "AI21 Labs",
        ["JINA_API_KEY"] = "Jina AI",
        ["LANGCHAIN_API_KEY"] = "LangSmith",
        ["LANGSMITH_API_KEY"] = "LangSmith",
        ["PINECONE_API_KEY"] = "Pinecone",
    };

    /// <summary>Non-secret / harness variables that match the token pattern but are not credentials.</summary>
    private static readonly HashSet<string> NonSecretNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "PWD", "OLDPWD", "GH_PAGER", "GIT_PAGER", "PAGER", "SSH_AUTH_SOCK",
        "GPG_AGENT_INFO", "OPENCODE", "KEY", "APIKEY", "TOKEN",
    };

    /// <summary>True when the variable name looks like a credential / API key.</summary>
    public static bool IsSecretName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        if (NonSecretNames.Contains(name)) return false;
        if (name.StartsWith("OPENCODE", StringComparison.OrdinalIgnoreCase)) return false;
        if (name.Contains("PUBLIC_KEY", StringComparison.OrdinalIgnoreCase)) return false;
        if (name.EndsWith("_PATH", StringComparison.OrdinalIgnoreCase)) return false;
        if (name.EndsWith("_SESSION_ID", StringComparison.OrdinalIgnoreCase)) return false;
        if (name.EndsWith("_FILEWATCHER", StringComparison.OrdinalIgnoreCase)) return false;
        if (name.EndsWith("_DISCOVERY", StringComparison.OrdinalIgnoreCase)) return false;
        return SecretNameRegex().IsMatch(name);
    }

    public static bool TryGetAiProvider(string name, out string provider) =>
        KnownAiKeys.TryGetValue(name, out provider!);

    /// <summary>Names that are never credentials, even when their value looks random (harness/session settings).</summary>
    public static bool IsIgnoredName(string name) =>
        NonSecretNames.Contains(name) || name.StartsWith("OPENCODE", StringComparison.OrdinalIgnoreCase);

    public static KeyCategory Categorize(string name)
    {
        if (KnownAiKeys.ContainsKey(name)) return KeyCategory.Ai;

        var upper = name.ToUpperInvariant();
        if (StartsAny(upper, "AWS_", "AZURE_", "GOOGLE_", "GCP_", "GCLOUD_", "DIGITALOCEAN_", "LINODE_",
                "CLOUDFLARE_", "CF_API", "CF_ACCOUNT", "ORACLE_", "OCI_", "IBM_", "ALIBABA_", "HUAWEI_", "DO_"))
            return KeyCategory.Cloud;

        if (StartsAny(upper, "DATABASE_", "DB_", "POSTGRES", "PG", "MYSQL", "MARIADB", "MONGO", "REDIS", "MSSQL", "SQL_", "COCKROACH", "CLICKHOUSE", "ELASTIC_", "NEO4J_", "SUPABASE_DB"))
            return KeyCategory.Database;

        if (StartsAny(upper, "STRIPE_", "PAYPAL_", "SQUARE_", "PAYSTACK_", "FLUTTERWAVE_", "YOCO_", "REVOLUT_", "LEMON_", "PADDLE_"))
            return KeyCategory.Payments;

        if (StartsAny(upper, "SLACK_", "DISCORD_", "TELEGRAM_", "TWILIO_", "SENDGRID_", "MAILGUN_", "POSTMARK_",
                "RESEND_", "WHATSAPP_", "META_", "FACEBOOK_", "PUSHER_", "FCM_", "ONESIGNAL_"))
            return KeyCategory.Messaging;

        if (StartsAny(upper, "GITHUB_", "GH_", "GITLAB_", "NPM_", "NODE_AUTH", "VERCEL_", "NETLIFY_", "DOCKER_",
                "KUBE", "HELM_", "TERRAFORM_", "TF_", "WRANGLER_", "SUPABASE_", "SENTRY_", "DATADOG_", "DD_",
                "NEW_RELIC_", "NGROK_", "SONAR_", "ATLASSIAN_", "JIRA_", "LINEAR_", "NOTION_", "FIGMA_", "OPENAI_ORG"))
            return KeyCategory.DevOps;

        return KeyCategory.Environment;
    }

    /// <summary>
    /// Names that hint at a connection string even without a standard secret-ish suffix
    /// (e.g. DATABASE_URL, REDIS_URL, SENTRY_DSN, *_CONNECTION_STRING).
    /// </summary>
    public static bool IsConnectionName(string name)
    {
        var upper = name.ToUpperInvariant();
        return upper.EndsWith("_URL", StringComparison.Ordinal) || upper.EndsWith("_URI", StringComparison.Ordinal)
            || upper.EndsWith("_DSN", StringComparison.Ordinal) || upper.EndsWith("_CONNECTION_STRING", StringComparison.Ordinal)
            || upper.EndsWith("_CONNECTION", StringComparison.Ordinal) || upper.EndsWith("_CONNSTR", StringComparison.Ordinal)
            || upper.EndsWith("_DATABASE", StringComparison.Ordinal);
    }

    private static bool StartsAny(string value, params string[] prefixes)
    {
        foreach (var p in prefixes)
            if (value.StartsWith(p, StringComparison.Ordinal)) return true;
        return false;
    }

    // API key / token / secret / password style names.
    [GeneratedRegex(
        @"(?:^|_)(?:API_?KEY|APIKEY|API_?TOKEN|ACCESS_?TOKEN|ACCESS_?KEY|AUTH_?TOKEN|AUTH_?KEY|SECRET(?:_KEY)?|TOKEN|PASSWORD|PASSWD|PRIVATE_?KEY|CLIENT_?SECRET|CREDENTIALS?|SIGNING_?KEY|ENCRYPTION_?KEY|MASTER_?KEY|PAT)(?:$|_|\d)|_(?:KEY|TOKEN|SECRET)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SecretNameRegex();
}
