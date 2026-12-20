using System.Text.RegularExpressions;
using KeyView.Core.Models;

namespace KeyView.Core.Scanning;

/// <summary>Result of value-shape analysis. <see cref="Strong"/> means a distinctive provider/format pattern matched.</summary>
public readonly record struct ShapeDetection(bool Matched, bool Strong, KeyCategory Category, string Label);

/// <summary>
/// Smart, local-only secret detection by value shape. Recognises well-known token prefixes, JWTs,
/// private-key blocks, credentialed connection strings, webhook URLs and generic high-entropy tokens.
/// Works purely on strings in memory — nothing is stored or transmitted.
/// </summary>
public static partial class SmartSecretDetector
{
    private static readonly (string Prefix, KeyCategory Category, string Label, bool AllowShort)[] PrefixRules =
    {
        ("sk-ant-", KeyCategory.Ai, "Anthropic API key", false),
        ("sk-proj-", KeyCategory.Ai, "OpenAI project key", false),
        ("sk-svcacct-", KeyCategory.Ai, "OpenAI service-account key", false),
        ("sk-admin-", KeyCategory.Ai, "OpenAI admin key", false),
        ("sk_live_", KeyCategory.Payments, "Stripe live secret key", false),
        ("sk_test_", KeyCategory.Payments, "Stripe test secret key", false),
        ("rk_live_", KeyCategory.Payments, "Stripe restricted key", false),
        ("rk_test_", KeyCategory.Payments, "Stripe restricted test key", false),
        ("pk_live_", KeyCategory.Payments, "Stripe publishable key", false),
        ("pk_test_", KeyCategory.Payments, "Stripe publishable test key", false),
        ("github_pat_", KeyCategory.DevOps, "GitHub fine-grained PAT", false),
        ("ghp_", KeyCategory.DevOps, "GitHub personal access token", false),
        ("gho_", KeyCategory.DevOps, "GitHub OAuth token", false),
        ("ghu_", KeyCategory.DevOps, "GitHub user-to-server token", false),
        ("ghs_", KeyCategory.DevOps, "GitHub server-to-server token", false),
        ("ghr_", KeyCategory.DevOps, "GitHub refresh token", false),
        ("glpat-", KeyCategory.DevOps, "GitLab personal access token", false),
        ("xoxb-", KeyCategory.Messaging, "Slack bot token", false),
        ("xoxp-", KeyCategory.Messaging, "Slack user token", false),
        ("xoxa-", KeyCategory.Messaging, "Slack app-level token", false),
        ("xapp-", KeyCategory.Messaging, "Slack app token", false),
        ("gsk_", KeyCategory.Ai, "Groq API key", false),
        ("hf_", KeyCategory.Ai, "Hugging Face token", false),
        ("r8_", KeyCategory.Ai, "Replicate API token", false),
        ("AIza", KeyCategory.Cloud, "Google API key", false),
        ("npm_", KeyCategory.DevOps, "npm access token", false),
        ("SG.", KeyCategory.Messaging, "SendGrid API key", false),
        ("dop_v1_", KeyCategory.Cloud, "DigitalOcean token", false),
        ("shpat_", KeyCategory.DevOps, "Shopify admin access token", false),
        ("shpss_", KeyCategory.DevOps, "Shopify shared secret", false),
        ("sq0atp-", KeyCategory.Payments, "Square access token", false),
        ("sq0csp-", KeyCategory.Payments, "Square secret", false),
        ("pypi-", KeyCategory.DevOps, "PyPI API token", false),
        ("age1", KeyCategory.Environment, "age secret key", false),
    };

    public static ShapeDetection DetectByValue(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return default;
        var v = value.Trim();

        // Stripe / OpenAI / Anthropic / etc. distinctive prefixes
        foreach (var rule in PrefixRules)
        {
            if (v.StartsWith(rule.Prefix, StringComparison.Ordinal) && v.Length >= rule.Prefix.Length + 8)
                return new ShapeDetection(true, true, rule.Category, rule.Label);
        }

        // Legacy OpenAI keys: sk-... (not sk-ant-/sk-proj-/sk_live etc. handled above)
        if (v.StartsWith("sk-", StringComparison.Ordinal) && v.Length >= 40 && v.Length <= 220 && OpenAiLegacyRegex().IsMatch(v))
            return new ShapeDetection(true, true, KeyCategory.Ai, "OpenAI API key");

        // AWS access key IDs
        if (v.Length == 20 && (v.StartsWith("AKIA", StringComparison.Ordinal) || v.StartsWith("ASIA", StringComparison.Ordinal)) && AwsKeyRegex().IsMatch(v))
            return new ShapeDetection(true, true, KeyCategory.Cloud, "AWS access key ID");

        // Twilio Account SID / API Key SID
        if (v.Length == 34 && v.StartsWith("AC", StringComparison.Ordinal) && HexRegex().IsMatch(v[2..]))
            return new ShapeDetection(true, true, KeyCategory.Messaging, "Twilio Account SID");
        if (v.Length == 34 && v.StartsWith("SK", StringComparison.Ordinal) && HexRegex().IsMatch(v[2..]))
            return new ShapeDetection(true, true, KeyCategory.Messaging, "Twilio API key SID");

        // Private key block embedded in a variable
        if (v.Contains("-----BEGIN", StringComparison.Ordinal) && v.Contains("PRIVATE KEY-----", StringComparison.Ordinal))
            return new ShapeDetection(true, true, KeyCategory.Environment, "PEM private key block");

        // Webhook URLs
        if (v.Contains("hooks.slack.com/services/", StringComparison.OrdinalIgnoreCase))
            return new ShapeDetection(true, true, KeyCategory.Messaging, "Slack webhook URL");
        if (v.Contains("discord.com/api/webhooks/", StringComparison.OrdinalIgnoreCase) || v.Contains("discordapp.com/api/webhooks/", StringComparison.OrdinalIgnoreCase))
            return new ShapeDetection(true, true, KeyCategory.Messaging, "Discord webhook URL");

        // Connection strings carrying a password: scheme://user:pass@host
        if (ConnectionStringRegex().IsMatch(v))
            return new ShapeDetection(true, true, KeyCategory.Database, "Connection string with password");

        // JSON Web Token
        if (v.StartsWith("eyJ", StringComparison.Ordinal) && JwtRegex().IsMatch(v))
            return new ShapeDetection(true, true, KeyCategory.Environment, "JWT token");

        // Generic high-entropy token (weak signal — must not override a known name category)
        if (v.Length >= 24 && v.Length <= 512 && GenericTokenRegex().IsMatch(v) && !LooksLikePathOrUrl(v) && IsHighEntropy(v))
            return new ShapeDetection(true, false, KeyCategory.Environment, "High-entropy token");

        return default;
    }

    public static double Entropy(string value)
    {
        if (string.IsNullOrEmpty(value)) return 0;
        var counts = new Dictionary<char, int>();
        foreach (var ch in value) counts[ch] = counts.TryGetValue(ch, out var c) ? c + 1 : 1;
        double len = value.Length, h = 0;
        foreach (var kv in counts) { double p = kv.Value / len; h -= p * Math.Log2(p); }
        return h;
    }

    private static bool IsHighEntropy(string value)
    {
        bool hasDigit = false, hasLetter = false;
        foreach (var ch in value)
        {
            if (char.IsDigit(ch)) hasDigit = true;
            else if (char.IsLetter(ch)) hasLetter = true;
        }
        return hasDigit && hasLetter && Entropy(value) >= 3.6;
    }

    private static bool LooksLikePathOrUrl(string value) =>
        value.Contains('/') && (value.StartsWith("/", StringComparison.Ordinal) || value.StartsWith("./", StringComparison.Ordinal)
            || value.StartsWith("~/", StringComparison.Ordinal) || value.Contains("://") || value.Count(c => c == '/') >= 2)
        || value.StartsWith("http", StringComparison.OrdinalIgnoreCase)
        || (value.Length > 2 && char.IsLetter(value[0]) && value[1] == ':');

    [GeneratedRegex(@"^sk-[A-Za-z0-9_\-]{32,}$")]
    private static partial Regex OpenAiLegacyRegex();

    [GeneratedRegex(@"^[A-Z0-9]{20}$")]
    private static partial Regex AwsKeyRegex();

    [GeneratedRegex(@"^[0-9a-fA-F]{32}$")]
    private static partial Regex HexRegex();

    [GeneratedRegex(@"[a-zA-Z][a-zA-Z0-9+.\-]*://[^:/\s@]+:[^@\s/]+@[^\s]+")]
    private static partial Regex ConnectionStringRegex();

    [GeneratedRegex(@"^eyJ[A-Za-z0-9_\-]{6,}\.[A-Za-z0-9_\-]{6,}\.[A-Za-z0-9_\-]{6,}$")]
    private static partial Regex JwtRegex();

    [GeneratedRegex(@"^[A-Za-z0-9_\-\.\+/=]+$")]
    private static partial Regex GenericTokenRegex();
}
