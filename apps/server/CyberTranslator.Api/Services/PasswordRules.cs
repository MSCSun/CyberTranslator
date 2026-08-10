namespace CyberTranslator.Api.Services;

public static class PasswordRules
{
    public const string RequirementMessage = "密码至少 8 位，并包含大小写字母、数字和特殊字符。";

    public static bool IsStrong(string password)
    {
        return password.Length >= 8
            && password.Any(char.IsUpper)
            && password.Any(char.IsLower)
            && password.Any(char.IsDigit)
            && password.Any(ch => !char.IsLetterOrDigit(ch));
    }
}
