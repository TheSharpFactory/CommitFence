using System.Text.Json;
using System.Text.Json.Serialization;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// The source-generated serialization code for the SDK options of a global.json: nothing is found by reflection.
/// </summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true)]
[JsonSerializable(typeof(DoctorGlobalJson))]
internal sealed partial class DoctorGlobalJsonContext : JsonSerializerContext
{
}