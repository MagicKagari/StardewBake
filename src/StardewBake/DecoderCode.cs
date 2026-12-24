using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;

namespace StardewBake;

// Recognizes SMAPI's PNG decoder by its compiled code instead of the SMAPI build, so that updates which
// leave the decoder alone keep working. Any difference, even a harmless one, counts as unknown.
internal static class DecoderCode
{
    // Identical in SMAPI 4.4.0 and 4.5.2.
    private const string Known = "A822C3EC01AED40E857920040F017ABB9962F30AF3A4D39C3FE5C35295D301C2";
    private const BindingFlags Declared = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
        | BindingFlags.DeclaredOnly;

    internal static MethodInfo Raw(Assembly smapi) => smapi
        .GetType("StardewModdingAPI.Framework.ContentManagers.ModContentManager")
        ?.GetMethod("LoadRawImageData", Declared, null, new[] { typeof(FileInfo), typeof(bool) }, null);

    internal static ConstructorInfo Result(Assembly smapi) => ResultType(smapi)
        ?.GetConstructor(Declared, null, new[] { typeof(int), typeof(int), typeof(Color[]) }, null);

    private static Type ResultType(Assembly smapi) => smapi.GetType("StardewModdingAPI.Framework.Content.RawTextureData");

    internal static bool Recognized(Assembly smapi) => Fingerprint(smapi) == Known;

    // Null when a member is missing.
    internal static string Fingerprint(Assembly smapi)
    {
        var members = new[] { nameof(IRawTextureData.Width), nameof(IRawTextureData.Height), nameof(IRawTextureData.Data) }
            .Select(name => (MethodBase)ResultType(smapi)?.GetMethod("get_" + name, Declared))
            .Prepend(Result(smapi)).Prepend(Raw(smapi)).ToArray();
        if (members.Any(m => m?.GetMethodBody() == null))
            return null;
        var text = new StringBuilder();
        foreach (var member in members)
            Describe(member, text);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    // Names replace metadata tokens, which change with every build. Harmony reads the original code, not patches.
    private static void Describe(MethodBase method, StringBuilder text)
    {
        var body = method.GetMethodBody();
        text.Append(Name(method)).Append('\n');
        foreach (var local in body.LocalVariables)
            text.Append(local).Append('\n');
        foreach (var c in body.ExceptionHandlingClauses)
            text.Append(CultureInfo.InvariantCulture,
                $"{c.Flags} {c.TryOffset} {c.TryLength} {c.HandlerOffset} {c.HandlerLength}\n");
        foreach (var (code, value) in PatchProcessor.ReadMethodBody(method))
            text.Append(code).Append(' ').Append(Name(value)).Append('\n');
    }

    private static string Name(object value) => value is MemberInfo { DeclaringType: { } type }
        ? type + "::" + value
        : Convert.ToString(value, CultureInfo.InvariantCulture);
}
