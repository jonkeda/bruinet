using Bruinet.C4.Models;
using Bruinet.C4.Syntax;

namespace Bruinet.C4.Dsl;

// A type a model names by its full name, as upstream loads a class by name: an importer, a plugin. Only when the person
// allowed code; found among the assemblies already loaded.
internal static class CodeTypes
{
    private static readonly HashSet<string> Loaded = new(StringComparer.OrdinalIgnoreCase);

    // folder: the model's folder, whose plugins/*.dll are loaded first, as upstream loads the jars beside a model.
    public static T Create<T>(string name, ReadOptions options, string what, string? folder = null, string? parameter = null)
        where T : class
    {
        if (!options.AllowCode)
        {
            throw new ModelException(Codes.CodeNotAllowed, $"{what} {name} is code, and code in a model runs only when it is allowed");
        }

        LoadPlugins(folder);
        var type = Find(name);
        if (parameter is null ? type.GetConstructor(Type.EmptyTypes) is null : type.GetConstructor([typeof(string)]) is null)
        {
            throw new ModelException(Codes.TypeNotFound, $"{name} has no constructor that takes {(parameter is null ? "no parameters" : "one string")}");
        }

        if (!typeof(T).IsAssignableFrom(type))
        {
            throw new ModelException(Codes.TypeNotFound, $"{name} is not a {typeof(T).Name}");
        }

        return (T)(parameter is null ? Activator.CreateInstance(type)! : Activator.CreateInstance(type, parameter)!);
    }

    private static Type Find(string name)
    {
        var type = AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => !a.IsDynamic)
            .Select(a => a.GetType(name, throwOnError: false))
            .FirstOrDefault(t => t is not null);
        if (type is null)
        {
            var hint = name.StartsWith("com.", StringComparison.Ordinal) || name.StartsWith("org.", StringComparison.Ordinal)
                ? "this is a Java class, which Bruinet.C4 does not run; write it in C# and name the C# type"
                : Codes.TypeNotFound.Hint;
            throw new ModelException(Codes.TypeNotFound, $"{name} was not found", hint);
        }

        return type;
    }

    private static void LoadPlugins(string? folder)
    {
        var plugins = folder is null ? null : Path.Combine(folder, "plugins");
        if (plugins is null || !Directory.Exists(plugins))
        {
            return;
        }

        lock (Loaded)
        {
            foreach (var dll in Directory.GetFiles(plugins, "*.dll").Order(StringComparer.Ordinal).Where(Loaded.Add))
            {
                // From the bytes, into the default context: the file is not locked, so a plugin can be built again while a
                // server runs, and the plugins of one folder find each other by name.
                using var image = File.OpenRead(dll);
                System.Runtime.Loader.AssemblyLoadContext.Default.LoadFromStream(image);
            }
        }
    }
}
