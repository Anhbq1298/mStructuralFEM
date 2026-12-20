using Mono.Cecil;

namespace Architecture;

/// <summary>Finds views that a ViewModel names in its code, fields or signatures, with the classes the compiler makes for its lambdas.</summary>
internal static class ViewModelReferences
{
    public static string[] Find(string assembly, IReadOnlySet<string> views)
    {
        using var module = ModuleDefinition.ReadModule(assembly);
        return [.. module.Types.Where(t => t.Name.Split('`')[0] is var name && (name.EndsWith("ViewModel", StringComparison.Ordinal) || name.EndsWith("ViewModelBase", StringComparison.Ordinal)))
            .SelectMany(owner => All(owner).SelectMany(Named).SelectMany(Flat).Where(t => views.Contains(t.FullName))
                .Select(t => $"{owner.Name} names {t.Name}")).Distinct().Order(StringComparer.Ordinal)];
    }

    private static IEnumerable<TypeDefinition> All(TypeDefinition type) => type.NestedTypes.SelectMany(All).Prepend(type);

    private static IEnumerable<TypeReference?> Named(TypeDefinition type)
    {
        yield return type.BaseType;
        foreach (var field in type.Fields) yield return field.FieldType;
        foreach (var method in type.Methods)
        {
            yield return method.ReturnType;
            foreach (var parameter in method.Parameters) yield return parameter.ParameterType;
            if (!method.HasBody) continue;
            foreach (var variable in method.Body.Variables) yield return variable.VariableType;
            foreach (var step in method.Body.Instructions)
            {
                if (step.Operand is TypeReference named) yield return named;
                if (step.Operand is not MemberReference member) continue;
                yield return member.DeclaringType;
                if (member is GenericInstanceMethod generic) foreach (var argument in generic.GenericArguments) yield return argument;
            }
        }
    }

    private static IEnumerable<TypeReference> Flat(TypeReference? type) => type switch
    {
        null => [],
        GenericInstanceType generic => generic.GenericArguments.SelectMany(Flat).Append(generic.ElementType),
        TypeSpecification nested => Flat(nested.ElementType),
        _ => [type]
    };
}
