using System.Text.Json;

namespace Shared.Contracts;

public static class EventSerialization
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
}
