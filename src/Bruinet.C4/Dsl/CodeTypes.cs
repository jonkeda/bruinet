using Bruinet.C4.Models;
using Bruinet.C4.Syntax;

namespace Bruinet.C4.Dsl;

// A type a model names by its full name, as upstream loads a class by name: an importer, a plugin. Only when the person
// allowed code; found among the assemblies already loaded.
internal static class CodeTypes
{
    public static T Create<T>(string name, ReadOptions options, string what)
        where T : class
    {
        if (!options.AllowCode)
        {
            throw new ModelException(Codes.CodeNotAllowed, $"{what} {name} is code, and code in a model runs only when it is allowed");
        }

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

        if (!typeof(T).IsAssignableFrom(type) || type.GetConstructor(Type.EmptyTypes) is null)
        {
            throw new ModelException(Codes.TypeNotFound, $"{name} is not a {typeof(T).Name} with a constructor without parameters");
        }

        return (T)Activator.CreateInstance(type)!;
    }
}
