namespace ServiceDesk.Domain;

public static class EnumParser
{
    public static T Parse<T>(string? value, string errorCode) where T : struct, Enum
    {
        var text = value?.Trim() ?? "";
        if (text.Length == 0 ||
            char.IsDigit(text[0]) ||
            !Enum.TryParse<T>(text, ignoreCase: true, out var parsed) ||
            !Enum.IsDefined(parsed))
        {
            throw new ServiceDeskException(
                400,
                errorCode,
                $"{typeof(T).Name} value '{value}' is not recognized.");
        }

        return parsed;
    }
}
