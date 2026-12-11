using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace SkyrimForge.PapyrusScripts;

/// <summary>
/// Reports a game object that an async method, lambda, or local function obtains and then reads after an await, by which time the game can have freed it.
/// </summary>
/// <remarks>
/// A game object is a value of a type that implements IAddressable, or a nullable one, or of IPapyrusReceiver, which can be a view, with four exceptions.
/// An instance of a script class counts as the object to which it is bound, its Receiver, since using its members reads that object.
/// PlayerCharacter is one exception: the game does not free the player. For the same reason, the Actor that GameScript.GetPlayer returns is not reported,
/// nor an instance that a script class's Bind, GetBound, or GetIfBound returns for an object that is not reported, such as the player.
/// An instance that its FromScriptObject returns is not reported either, since its members call a script object, which only a release frees.
/// Once it is released, its members throw rather than read freed memory.
/// A form type whose values cannot be references is another: the game does not free a form a plugin file declares.
/// A value of a reference type, of a type a reference converts to, such as Form, or of an interface a reference implements, such as IForm, can be a reference.
/// An alias is the third, since it exists as long as its quest.
/// Setting and SubtitleManager are the fourth: each stayed the same object across save loads and a return to the main menu,
/// and the game's own settings lie in the executable's image, which the game does not free.
/// A form or quest created at run time, which a load or a return to the main menu frees, is therefore not reported either.
/// One in a parameter, in a field, or in a member that a struct parameter's type declares is obtained before the function begins,
/// and any other one at the end of the expression that reads it from the game, after any await within that expression.
/// A foreach loop's variable is obtained as each iteration begins.
/// Neither copying one into a local nor testing it for null reads the game's memory, so neither is reported.
/// A read is taken to run after an await unless a block that contains the await, and not the read, ends in a return or a throw.
/// An await in another branch of an if or switch that contains the read is not counted, unless both are in a loop whose iterations begin after the game object is obtained.
/// A foreach loop's collection and a for loop's initializers run once, before the iterations.
/// An await using declaration is not counted.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class GameObjectAfterAwaitAnalyzer : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor gameObjectAfterAwait = new("SF0005", "A game object is read after an await",
        "{0} addresses the game's memory, which the game can free during an await before this read. "
        + "Read the values needed from it before the await. For a reference, read its Handle before the await and the Handle's Reference after it; "
        + "for a script bound to a reference, call GetBound with that Reference after the await. "
        + "For a script, or an active magic effect to which a script is bound, pass the script class's GetScriptObject(receiver), "
        + "or call.Self.GetScriptObject() in a native called on the script, to the class's FromScriptObject before the await and use the instance it returns after the await. "
        + "The instance's Receiver is the object to which the script is bound until the game unbinds the script, after which it throws. "
        + "Dispose the script object once no code uses it. "
        + "For a form typed Form that is not a reference, cast it before the await to its own type, such as Weapon, or with AsTESBoundObject() for any base object.",
        "SkyrimForge.Game", DiagnosticSeverity.Warning, isEnabledByDefault: true);

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [gameObjectAfterAwait];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(startContext =>
        {
            Compilation compilation = startContext.Compilation;
            if (compilation.GetTypeByMetadataName("SkyrimForge.Game.IAddressable") is not { } addressableType
                || compilation.GetTypeByMetadataName("SkyrimForge.Game.IForm") is not { } formInterface
                || compilation.GetTypeByMetadataName("SkyrimForge.Game.IObjectReference") is not { } referenceInterface
                || compilation.GetTypeByMetadataName("SkyrimForge.Game.IAlias") is not { } aliasInterface)
            {
                return;
            }
            INamedTypeSymbol?[] lastingTypes = [.. new[] { "PlayerCharacter", "Setting", "SubtitleManager" }.Select(name => compilation.GetTypeByMetadataName("SkyrimForge.Game." + name))];
            ISymbol? getPlayer = compilation.GetTypeByMetadataName("SkyrimForge.Papyrus.GameScript")?.GetMembers("GetPlayer").FirstOrDefault();
            INamedTypeSymbol? referenceType = compilation.GetTypeByMetadataName("SkyrimForge.Game.ObjectReference");
            INamedTypeSymbol? dispatcherType = compilation.GetTypeByMetadataName("SkyrimForge.Papyrus.PapyrusScriptDispatcher");
            INamedTypeSymbol? receiverInterface = compilation.GetTypeByMetadataName("SkyrimForge.Game.IPapyrusReceiver");
            // A value of a type a reference converts to, such as Form, or of an interface a reference implements, such as IForm, can be a reference.
            ImmutableArray<ITypeSymbol> referenceBases = [.. referenceType?.GetMembers("op_Implicit").OfType<IMethodSymbol>().Select(conversion => conversion.ReturnType) ?? []];
            bool Implements(ITypeSymbol type, INamedTypeSymbol interfaceType) =>
                SymbolEqualityComparer.Default.Equals(type, interfaceType) || type.AllInterfaces.Contains(interfaceType, SymbolEqualityComparer.Default);
            bool CanBeReference(ITypeSymbol type) => Implements(type, referenceInterface) || type.TypeKind switch
            {
                TypeKind.Struct => referenceBases.Contains(type, SymbolEqualityComparer.Default),
                TypeKind.Interface => referenceType?.AllInterfaces.Contains(type, SymbolEqualityComparer.Default) != false,
                _ => true
            };
            bool IsExempt(ITypeSymbol type) => lastingTypes.Contains(type, SymbolEqualityComparer.Default) || Implements(type, aliasInterface)
                || Implements(type, formInterface) && !CanBeReference(type);
            // An instance of a script class, which its Bind and GetBound return, reads the object to which it is bound, its Receiver, as its members are used.
            ITypeSymbol? GetScriptReceiverType(ITypeSymbol type)
            {
                for (ITypeSymbol? current = type; current is { TypeKind: TypeKind.Class }; current = current.BaseType)
                {
                    if (current.GetMembers("Receiver").OfType<IPropertySymbol>().FirstOrDefault(property => !property.IsStatic) is { } receiver
                        && current.GetMembers("Dispatcher").OfType<IPropertySymbol>().Any(property => property.IsStatic && SymbolEqualityComparer.Default.Equals(property.Type, dispatcherType)))
                    {
                        return receiver.Type;
                    }
                }
                return null;
            }
            startContext.RegisterOperationAction(operationContext =>
            {
                (bool isAsync, IOperation? body) = operationContext.Operation switch
                {
                    IMethodBodyOperation methodBody => (operationContext.ContainingSymbol is IMethodSymbol { IsAsync: true }, (IOperation?)methodBody.BlockBody ?? methodBody.ExpressionBody),
                    IAnonymousFunctionOperation function => (function.Symbol.IsAsync, function.Body),
                    ILocalFunctionOperation localFunction => (localFunction.Symbol.IsAsync, localFunction.Body),
                    _ => (false, null)
                };
                if (isAsync && body != null)
                {
                    new FunctionAnalysis(body, addressableType, receiverInterface, IsExempt, GetScriptReceiverType, getPlayer).Report(operationContext.ReportDiagnostic);
                }
            }, OperationKind.MethodBody, OperationKind.AnonymousFunction, OperationKind.LocalFunction);
        });
    }

    private sealed class FunctionAnalysis
    {
        private readonly INamedTypeSymbol addressableType;
        private readonly INamedTypeSymbol? receiverInterface;
        private readonly System.Func<ITypeSymbol, bool> isExempt;
        private readonly System.Func<ITypeSymbol, ITypeSymbol?> getScriptReceiverType;
        private readonly ISymbol? getPlayer;
        // The function's own operations in source order, without those of a lambda or local function in it, which run when that function is called.
        private readonly List<IOperation> operations = [];
        private readonly List<IOperation> awaits;
        // Each local's and parameter's assignments in source order, with the origin of the assigned game object, or null for any other value.
        private readonly Dictionary<ISymbol, List<(int Position, int? Origin)>> assignments = [with(SymbolEqualityComparer.Default)];

        internal FunctionAnalysis(IOperation body, INamedTypeSymbol addressableType, INamedTypeSymbol? receiverInterface, System.Func<ITypeSymbol, bool> isExempt,
            System.Func<ITypeSymbol, ITypeSymbol?> getScriptReceiverType, ISymbol? getPlayer)
        {
            this.addressableType = addressableType;
            this.receiverInterface = receiverInterface;
            this.isExempt = isExempt;
            this.getScriptReceiverType = getScriptReceiverType;
            this.getPlayer = getPlayer;
            AddOperations(body);
            operations.Sort((first, second) => first.Syntax.SpanStart.CompareTo(second.Syntax.SpanStart));
            awaits = [.. operations.Where(IsAwait)];
        }

        internal void Report(System.Action<Diagnostic> reportDiagnostic)
        {
            if (awaits.Count == 0)
            {
                return;
            }
            // An assignment is recorded where it ends, after the assignments within it, such as a pattern's in its initializer.
            foreach (IOperation operation in operations.OrderBy(operation => operation.Syntax.Span.End))
            {
                RecordAssignment(operation);
            }
            HashSet<ISymbol> reported = [with(SymbolEqualityComparer.Default)];
            foreach (IOperation operation in operations)
            {
                if (GetReadOrigin(operation) is { } origin && IsAwaitedSince(origin, operation) && !IsCopyOrNullTest(operation) && reported.Add(GetReadSymbol(operation)))
                {
                    reportDiagnostic(Diagnostic.Create(gameObjectAfterAwait, operation.Syntax.GetLocation(), operation.Syntax.ToString()));
                }
            }
        }

        private void AddOperations(IOperation operation)
        {
            foreach (IOperation child in operation.ChildOperations)
            {
                if (child is not (IAnonymousFunctionOperation or ILocalFunctionOperation))
                {
                    operations.Add(child);
                    AddOperations(child);
                }
            }
        }

        // An await using declaration awaits at the end of its block, which is not tracked, so it is not counted.
        private static bool IsAwait(IOperation operation) => operation is IAwaitOperation or IForEachLoopOperation { IsAsynchronous: true } or IUsingOperation { IsAsynchronous: true };

        // Each local, parameter, field, or member a struct parameter's type declares is reported at its first read after an await.
        private static ISymbol GetReadSymbol(IOperation read) => read switch
        {
            ILocalReferenceOperation local => local.Local,
            IParameterReferenceOperation reference => reference.Parameter,
            _ => ((IMemberReferenceOperation)read).Member
        };

        // The origin of a game object in a local, a parameter, a field, or a member a struct parameter's type declares, or null for any other operation.
        private int? GetReadOrigin(IOperation operation) => !IsGameObject(operation.Type) || IsAssignedHere(operation) ? null : operation switch
        {
            ILocalReferenceOperation local => GetVariableOrigin(local.Local, local.Syntax.SpanStart),
            IParameterReferenceOperation parameter => GetVariableOrigin(parameter.Parameter, parameter.Syntax.SpanStart),
            IFieldReferenceOperation => -1,
            IMemberReferenceOperation member when IsStructParameterMember(member) => -1,
            _ => null
        };

        private static bool IsAssignedHere(IOperation reference) => reference.Parent switch
        {
            ISimpleAssignmentOperation assignment => assignment.Target == reference,
            // A tuple nested in a deconstruction's target is assigned as the outer tuple is.
            ITupleOperation tuple => tuple.Parent is IDeclarationExpressionOperation
                || tuple.Parent is IDeconstructionAssignmentOperation deconstruction && deconstruction.Target == tuple
                || tuple.Parent is ITupleOperation && IsAssignedHere(tuple),
            IDeclarationExpressionOperation or IArgumentOperation { Parameter.RefKind: RefKind.Out } => true,
            _ => false
        };

        private bool IsStructParameter(IOperation? operation) => operation is IParameterReferenceOperation { Type: { IsValueType: true } type } && !IsAddressable(type);

        // The members a struct parameter's type declares are copies made before the function begins.
        // An extension member, such as FormId's Form, is computed where it is read.
        private bool IsStructParameterMember(IMemberReferenceOperation member) =>
            IsStructParameter(member.Instance) && SymbolEqualityComparer.Default.Equals(member.Member.ContainingType, member.Instance!.Type);

        private bool IsGameObject(ITypeSymbol? type)
        {
            if (type is INamedTypeSymbol nullable && IsNullable(nullable))
            {
                type = nullable.TypeArguments[0];
            }
            type = type is null ? null : getScriptReceiverType(type) ?? type;
            return IsAddressable(type) && !isExempt(type!);
        }

        private bool IsAddressable(ITypeSymbol? type)
        {
            if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
            {
                type = nullable.TypeArguments[0];
            }
            return type switch
            {
                null => false,
                ITypeParameterSymbol typeParameter => typeParameter.ConstraintTypes.Any(IsAddressable),
                // A value typed IPapyrusReceiver can be a view, which an await can free, or a script object.
                _ => SymbolEqualityComparer.Default.Equals(type, addressableType) || type.AllInterfaces.Contains(addressableType, SymbolEqualityComparer.Default)
                    || SymbolEqualityComparer.Default.Equals(type, receiverInterface)
            };
        }

        private void RecordAssignment(IOperation operation)
        {
            switch (operation)
            {
                case IVariableDeclaratorOperation { Initializer: { } initializer } declarator:
                    AddAssignment(declarator.Symbol, operation.Syntax.Span.End, GetOrigin(initializer.Value));
                    break;
                case ISimpleAssignmentOperation { Target: ILocalReferenceOperation target } assignment:
                    AddAssignment(target.Local, operation.Syntax.Span.End, GetOrigin(assignment.Value));
                    break;
                case ISimpleAssignmentOperation { Target: IParameterReferenceOperation target } assignment:
                    AddAssignment(target.Parameter, operation.Syntax.Span.End, GetOrigin(assignment.Value));
                    break;
                case IDeclarationPatternOperation { DeclaredSymbol: ILocalSymbol local } pattern:
                    AddAssignment(local, operation.Syntax.Span.End, GetPatternOrigin(pattern));
                    break;
                case IRecursivePatternOperation { DeclaredSymbol: ILocalSymbol local } pattern:
                    AddAssignment(local, operation.Syntax.Span.End, GetPatternOrigin(pattern));
                    break;
                case IDeconstructionAssignmentOperation { Target: var target, Value: var value }:
                    int origin = IsStructParameter(value) ? -1 : value.Syntax.Span.End;
                    // A variable whose member is assigned, such as script in script.Count, is read rather than assigned.
                    foreach (IOperation variable in target.DescendantsAndSelf()
                        .Where(element => element is ILocalReferenceOperation or IParameterReferenceOperation && IsAssignedHere(element)))
                    {
                        AddAssignment(GetReadSymbol(variable), operation.Syntax.Span.End, origin);
                    }
                    break;
                // The called function assigns an out argument after the other arguments are evaluated.
                case IArgumentOperation { Parameter.RefKind: RefKind.Out, Value: var value, Parent: { } call }
                    when (value is IDeclarationExpressionOperation declaration ? declaration.Expression : value) is ILocalReferenceOperation target:
                    AddAssignment(target.Local, operation.Syntax.Span.End, call.Syntax.Span.End);
                    break;
                // A foreach loop assigns its variables as each iteration begins, after its collection is evaluated.
                case IForEachLoopOperation loop:
                    int collectionEnd = loop.Collection.Syntax.Span.End;
                    foreach (ILocalSymbol local in loop.Locals)
                    {
                        AddAssignment(local, collectionEnd, collectionEnd);
                    }
                    break;
            }
        }

        private void AddAssignment(ISymbol variable, int position, int? origin)
        {
            if (!assignments.TryGetValue(variable, out List<(int Position, int? Origin)>? variableAssignments))
            {
                assignments[variable] = variableAssignments = [];
            }
            ITypeSymbol type = variable is ILocalSymbol local ? local.Type : ((IParameterSymbol)variable).Type;
            variableAssignments.Add((position, IsGameObject(type) ? origin : null));
        }

        // A parameter is obtained before the function begins, until the function assigns it.
        private int? GetVariableOrigin(ISymbol variable, int position)
        {
            List<(int Position, int? Origin)>? variableAssignments = assignments.TryGetValue(variable, out List<(int Position, int? Origin)>? found) ? found : null;
            int index = variableAssignments?.FindLastIndex(assignment => assignment.Position <= position) ?? -1;
            return index >= 0 ? variableAssignments![index].Origin : variable is IParameterSymbol ? -1 : null;
        }

        // A game object's origin is the position after which an await can free it: -1 for one obtained before the function begins,
        // the end of the expression that reads it from the game for any other, since an await within that expression precedes the read,
        // or null for the player, for a script instance bound to it or calling a script object, and for a value that is not a game object.
        private int? GetOrigin(IOperation? operation)
        {
            if (operation == null || !IsGameObject(operation.Type))
            {
                return null;
            }
            return operation switch
            {
                IAwaitOperation { Operation: IInvocationOperation invocation } when SymbolEqualityComparer.Default.Equals(invocation.TargetMethod, getPlayer) => null,
                IInvocationOperation invocation when IsBinding(invocation.TargetMethod) && GetOrigin(invocation.Arguments[0].Value) == null => null,
                ILocalReferenceOperation local => GetVariableOrigin(local.Local, local.Syntax.SpanStart),
                IParameterReferenceOperation parameter => GetVariableOrigin(parameter.Parameter, parameter.Syntax.SpanStart),
                IFieldReferenceOperation => -1,
                IMemberReferenceOperation member when IsStructParameterMember(member) => -1,
                IPropertyReferenceOperation { Property.Name: "Value", Instance: var instance } when IsNullable(instance?.Type) => GetOrigin(instance),
                IInvocationOperation { TargetMethod.Name: "GetValueOrDefault", Instance: var instance } when IsNullable(instance?.Type) => GetOrigin(instance),
                IConversionOperation conversion => GetOrigin(conversion.Operand),
                IConditionalAccessOperation conditionalAccess => GetOrigin(conditionalAccess.WhenNotNull),
                IConditionalAccessInstanceOperation instance => GetOrigin(FindConditionalAccess(instance)?.Operation),
                ICoalesceOperation coalesce => Earliest(GetOrigin(coalesce.Value), GetOrigin(coalesce.WhenNull)),
                IConditionalOperation conditional => Earliest(GetOrigin(conditional.WhenTrue), GetOrigin(conditional.WhenFalse)),
                _ => operation.Syntax.Span.End
            };
        }

        // A script class's Bind, GetBound, and GetIfBound return an instance bound to their one argument, and FromScriptObject one that calls its argument, a script object.
        private bool IsBinding(IMethodSymbol method) => method is { IsStatic: true, Name: "Bind" or "GetBound" or "GetIfBound" or "FromScriptObject", Parameters.Length: 1 }
            && getScriptReceiverType(method.ContainingType) != null;

        // A local a pattern declares is the matched value itself if the pattern is the outermost one, and otherwise a member read from it where the pattern matches.
        private int? GetPatternOrigin(IPatternOperation pattern)
        {
            IOperation? parent = pattern.Parent;
            // A pattern inside a negated or binary (and, or) pattern matches the same value.
            while (parent is INegatedPatternOperation or IBinaryPatternOperation)
            {
                parent = parent.Parent;
            }
            return GetMatchedValue(parent) is { } matched ? GetOrigin(matched) ?? pattern.Syntax.SpanStart : pattern.Syntax.SpanStart;
        }

        // The value that an is expression, a switch expression arm, or a switch statement's case clause matches, or null for any other operation.
        private static IOperation? GetMatchedValue(IOperation? operation) => operation switch
        {
            IIsPatternOperation isPattern => isPattern.Value,
            ISwitchExpressionArmOperation { Parent: ISwitchExpressionOperation switchExpression } => switchExpression.Value,
            IPatternCaseClauseOperation { Parent.Parent: ISwitchOperation switchStatement } => switchStatement.Value,
            _ => null
        };

        private static int? Earliest(int? first, int? second) => first == null ? second : second == null ? first : System.Math.Min(first.Value, second.Value);

        private static bool IsNullable(ITypeSymbol? type) => type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T };

        private static IConditionalAccessOperation? FindConditionalAccess(IConditionalAccessInstanceOperation instance)
        {
            for (IOperation current = instance; current.Parent is { } parent; current = parent)
            {
                if (parent is IConditionalAccessOperation conditionalAccess && conditionalAccess.WhenNotNull == current)
                {
                    return conditionalAccess;
                }
            }
            return null;
        }

        // Whether the read can run after an await that follows the origin, or after one in a loop that repeats the read and whose iterations begin after the origin.
        // A later iteration of the loop can run the read after an await in another branch.
        private bool IsAwaitedSince(int origin, IOperation read)
        {
            int position = read.Syntax.SpanStart;
            IOperation[] loops = [.. Ancestors(read).OfType<ILoopOperation>().Where(loop => GetIterationStart(loop) is int start && start > origin && position >= start)];
            return awaits.Any(awaitOperation =>
                awaitOperation.Syntax.SpanStart >= origin && awaitOperation.Syntax.Span.End <= position && !AreInExclusiveBranches(awaitOperation, read)
                    && CanRunAfter(read.Syntax.Span, awaitOperation)
                || loops.Any(loop => loop.Syntax.Span.Contains(awaitOperation.Syntax.Span) && CanRunAfter(loop.Syntax.Span, awaitOperation)));
        }

        // The position at which a loop's iterations begin: after a foreach loop's collection or a for loop's initializers, each of which runs once.
        private static int GetIterationStart(ILoopOperation loop) => loop switch
        {
            IForEachLoopOperation forEach => forEach.Collection.Syntax.Span.End,
            IForLoopOperation { Before.IsEmpty: false } forLoop => forLoop.Before.Last().Syntax.Span.End,
            _ => loop.Syntax.SpanStart
        };

        // Whether the await and the read are in different branches of one if, conditional expression, switch statement, or switch expression.
        private static bool AreInExclusiveBranches(IOperation awaitOperation, IOperation read)
        {
            List<IOperation> readPath = [read, .. Ancestors(read)];
            IOperation awaitBranch = awaitOperation;
            foreach (IOperation ancestor in Ancestors(awaitOperation))
            {
                int index = readPath.IndexOf(ancestor);
                if (index > 0)
                {
                    IOperation readBranch = readPath[index - 1];
                    return ancestor switch
                    {
                        IConditionalOperation conditional => awaitBranch != conditional.Condition && readBranch != conditional.Condition,
                        ISwitchOperation => awaitBranch is ISwitchCaseOperation && readBranch is ISwitchCaseOperation,
                        ISwitchExpressionOperation => awaitBranch is ISwitchExpressionArmOperation && readBranch is ISwitchExpressionArmOperation,
                        _ => false
                    };
                }
                awaitBranch = ancestor;
            }
            return false;
        }

        private static IEnumerable<IOperation> Ancestors(IOperation operation)
        {
            for (IOperation? current = operation.Parent; current != null; current = current.Parent)
            {
                yield return current;
            }
        }

        // Whether code in the span can run after the await: no block that contains the await, and not the span, ends in a return or a throw.
        // For a loop, the span is the whole loop, so an await that leaves the loop by returning precedes no later iteration.
        private static bool CanRunAfter(TextSpan span, IOperation awaitOperation) =>
            !Ancestors(awaitOperation).OfType<IBlockOperation>().TakeWhile(block => !block.Syntax.Span.Contains(span))
                .Any(block => block.Operations.LastOrDefault() is IReturnOperation or IThrowOperation or IExpressionStatementOperation { Operation: IThrowOperation });

        // Copying a game object or testing it for null reads none of the game's memory.
        private static bool IsCopyOrNullTest(IOperation read)
        {
            IOperation current = read;
            while (current.Parent is IConversionOperation
                || current.Parent is IPropertyReferenceOperation { Property.Name: "Value", Instance: var valueInstance } && valueInstance == current && IsNullable(current.Type)
                || current.Parent is ICoalesceOperation
                || current.Parent is IConditionalOperation conditional && conditional.Condition != current)
            {
                current = current.Parent!;
            }
            return current.Parent switch
            {
                IVariableInitializerOperation => true,
                ISimpleAssignmentOperation { Target: ILocalReferenceOperation } assignment => assignment.Value == current,
                IPropertyReferenceOperation { Property.Name: "HasValue", Instance: var instance } => instance == current && IsNullable(current.Type),
                IIsPatternOperation isPattern => IsShallow(isPattern.Pattern),
                IBinaryOperation binary => binary.LeftOperand == current ? IsNull(binary.RightOperand) : IsNull(binary.LeftOperand),
                _ => false
            };
        }

        // A pattern that reads no member: a null or not-null test, a type test, or a declaration.
        private static bool IsShallow(IPatternOperation pattern) => pattern switch
        {
            IConstantPatternOperation constant => IsNull(constant.Value),
            INegatedPatternOperation negated => IsShallow(negated.Pattern),
            ITypePatternOperation or IDeclarationPatternOperation or IDiscardPatternOperation => true,
            IRecursivePatternOperation recursive => recursive.PropertySubpatterns.Length == 0 && recursive.DeconstructionSubpatterns.Length == 0,
            _ => false
        };

        private static bool IsNull(IOperation operation) => operation is IConversionOperation conversion ? IsNull(conversion.Operand) : operation.ConstantValue is { HasValue: true, Value: null };
    }
}
