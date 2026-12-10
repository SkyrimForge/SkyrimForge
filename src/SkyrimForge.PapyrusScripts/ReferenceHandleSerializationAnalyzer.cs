using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace SkyrimForge.PapyrusScripts;

/// <summary>
/// Reports a type containing a ReferenceHandle that System.Text.Json is called to read or write, which throws, since a handle is valid only while the game runs.
/// </summary>
/// <remarks>
/// The types checked are a JsonSerializer method's type arguments, the type of the value a JsonSerializer method writes, and the type argument of GetRecordPair.
/// A type contains a handle if it is one, or through an array's element type, a generic type's type arguments,
/// or the public instance properties and fields of a type declared in source.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ReferenceHandleSerializationAnalyzer : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor serializedHandle = new("SF0006", "A ReferenceHandle is read or written as JSON",
        "{0} contains a ReferenceHandle, which System.Text.Json does not read or write, since a handle is valid only while the game runs. Store the reference's FormId instead.",
        "SkyrimForge.Game", DiagnosticSeverity.Warning, isEnabledByDefault: true);

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [serializedHandle];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(startContext =>
        {
            if (startContext.Compilation.GetTypeByMetadataName("SkyrimForge.Game.ReferenceHandle`1") is not { } handleType)
            {
                return;
            }
            INamedTypeSymbol? serializerType = startContext.Compilation.GetTypeByMetadataName("System.Text.Json.JsonSerializer");
            startContext.RegisterOperationAction(operationContext =>
            {
                var invocation = (IInvocationOperation)operationContext.Operation;
                IMethodSymbol method = invocation.TargetMethod;
                IEnumerable<ITypeSymbol> types = SymbolEqualityComparer.Default.Equals(method.ContainingType, serializerType)
                    ? method.TypeArguments.Concat(invocation.Arguments.Where(argument => argument.Parameter?.Name == "value")
                        .Select(argument => argument.Value is IConversionOperation conversion ? conversion.Operand.Type : argument.Value.Type).OfType<ITypeSymbol>())
                    : method.Name == "GetRecordPair" && method.ContainingNamespace?.ToDisplayString() == "SkyrimForge" ? method.TypeArguments : [];
                if (types.FirstOrDefault(type => ContainsHandle(type, handleType, [with(SymbolEqualityComparer.Default)])) is { } serialized)
                {
                    operationContext.ReportDiagnostic(Diagnostic.Create(serializedHandle, invocation.Syntax.GetLocation(), serialized.ToDisplayString()));
                }
            }, OperationKind.Invocation);
        });
    }

    private static bool ContainsHandle(ITypeSymbol type, INamedTypeSymbol handleType, HashSet<ITypeSymbol> visited)
    {
        if (!visited.Add(type))
        {
            return false;
        }
        return type switch
        {
            IArrayTypeSymbol array => ContainsHandle(array.ElementType, handleType, visited),
            INamedTypeSymbol named => SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, handleType)
                || named.TypeArguments.Any(argument => ContainsHandle(argument, handleType, visited))
                || named.Locations.Any(location => location.IsInSource) && named.GetMembers().Any(member => member is { IsStatic: false, DeclaredAccessibility: Accessibility.Public }
                    && member switch
                    {
                        IPropertySymbol property => ContainsHandle(property.Type, handleType, visited),
                        IFieldSymbol field => ContainsHandle(field.Type, handleType, visited),
                        _ => false
                    }),
            _ => false
        };
    }
}
