using System.Text.Json.Serialization;

namespace Mop.Core.Localization;

[JsonSerializable(typeof(Dictionary<string, string>))]
internal sealed partial class LocJsonContext : JsonSerializerContext;
