using System.Text.Json;

namespace PortableKiosk.Web;

public static class SessionJsonExtensions
{
    public static T? GetJson<T>(this ISession session, string key)
    {
        if (!session.TryGetValue(key, out var bytes))
            return default;

        return JsonSerializer.Deserialize<T>(bytes);
    }

    public static void SetJson<T>(this ISession session, string key, T value) =>
        session.Set(key, JsonSerializer.SerializeToUtf8Bytes(value));
}
