using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Content.IntegrationTests;
using Content.IntegrationTests.Utility;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Reflection;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Serialization.Markdown.Validation;
using Robust.Shared.Serialization.Markdown.Value;
using Robust.Shared.Timing;
using Robust.Shared.Utility;
using Robust.UnitTesting;
using Robust.UnitTesting.Pool;

namespace Content.YAMLLinter
{
    internal static class Program
    {
        private static readonly ExternalTestContext TestContext = new("YAML Linter", StreamWriter.Null);

        private static async Task<int> Main(string[] _)
        {
            GameDataScrounger.NoScrounging = true; // Ugly hack for YAML Linter.
            PoolManager.Startup();
            var stopwatch = new Stopwatch();
            stopwatch.Start();

            var (errors, fieldErrors) = await RunValidation();

            var count = errors.Count + fieldErrors.Count;

            if (count == 0)
            {
                Console.WriteLine($"No errors found in {(int) stopwatch.Elapsed.TotalMilliseconds} ms.");
                PoolManager.Shutdown();
                return 0;
            }

            foreach (var (file, errorHashset) in errors)
            {
                foreach (var errorNode in errorHashset)
                {
                    // TODO YAML LINTER Fix inheritance
                    // If a parent/abstract prototype has na error, this will misreport the file name (but with the correct line/column).
                    Console.WriteLine($"::error in {file}({errorNode.Node.Start.Line},{errorNode.Node.Start.Column})  {errorNode.ErrorReason}");
                }
            }

            foreach (var error in fieldErrors)
            {
                Console.WriteLine(error);
            }

            Console.WriteLine($"{count} errors found in {(int) stopwatch.Elapsed.TotalMilliseconds} ms.");
            PoolManager.Shutdown();
            return -1;
        }

        private static async Task<(Dictionary<string, HashSet<ErrorNode>> YamlErrors, List<string> FieldErrors)> ValidateInstance(
            RobustIntegrationTest.IntegrationInstance instance)
        {
            var protoMan = instance.ResolveDependency<IPrototypeManager>();
            Dictionary<string, HashSet<ErrorNode>> yamlErrors = default!;
            List<string> fieldErrors = default!;

            await instance.WaitPost(() =>
            {
                var engineErrors = protoMan.ValidateDirectory(new ResPath("/EnginePrototypes"), out var engPrototypes);
                yamlErrors = protoMan.ValidateDirectory(new ResPath("/Prototypes"), out var prototypes);

                // Merge engine & content prototypes
                foreach (var (kind, instances) in engPrototypes)
                {
                    if (prototypes.TryGetValue(kind, out var existing))
                        existing.UnionWith(instances);
                    else
                        prototypes[kind] = instances;
                }

                foreach (var (kind, set) in engineErrors)
                {
                    if (yamlErrors.TryGetValue(kind, out var existing))
                        existing.UnionWith(set);
                    else
                        yamlErrors[kind] = set;
                }

                fieldErrors = protoMan.ValidateStaticFields(prototypes);
            });

            return (yamlErrors, fieldErrors);
        }

        public static async Task<(Dictionary<string, HashSet<ErrorNode>> YamlErrors, List<string> FieldErrors)>
            RunValidation()
        {
            await using var pair = await PoolManager.GetServerClient(testContext: TestContext);
            var (clientAssemblies, serverAssemblies) = (GetAssemblies(pair.Client), GetAssemblies(pair.Server));

            // Group found types by their name, since there may be multiple with the same name
            // We double-check inheritance for matches later inside ShouldIncludeFieldError
            var serverTypes = serverAssemblies
                .SelectMany(n => n.GetTypes())
                .GroupBy(x => x.Name)
                .ToDictionary(x => x.Key, x => x.ToHashSet());
            var clientTypes = clientAssemblies
                .SelectMany(n => n.GetTypes())
                .GroupBy(x => x.Name)
                .ToDictionary(x => x.Key, x => x.ToHashSet());

            var yamlErrors = new Dictionary<string, HashSet<ErrorNode>>();

            var serverErrors = await ValidateInstance(pair.Server);
            var clientErrors = await ValidateInstance(pair.Client);

            var serverReflection = pair.Server.Resolve<IReflectionManager>();
            var clientReflection = pair.Client.Resolve<IReflectionManager>();

            var serverSerialization = pair.Server.Resolve<ISerializationManager>();
            var clientSerialization = pair.Client.Resolve<ISerializationManager>();

            foreach (var (key, val) in serverErrors.YamlErrors)
            {
                // Include all server errors marked as always relevant
                var newErrors = val.Where(n => n.AlwaysRelevant).ToHashSet();

                // We include sometimes-relevant errors if they exist both for the client & server
                if (clientErrors.YamlErrors.TryGetValue(key, out var clientVal))
                    newErrors.UnionWith(val.Intersect(clientVal));

                // Include any errors that relate to server-only types
                foreach (var errorNode in val)
                {
                    if (ShouldIncludeFieldError(errorNode, clientTypes, clientReflection, clientSerialization))
                        newErrors.Add(errorNode);
                }

                if (newErrors.Count != 0)
                    yamlErrors[key] = newErrors;
            }

            // Next add any always-relevant client errors.
            foreach (var (key, val) in clientErrors.YamlErrors)
            {
                var newErrors = val.Where(n => n.AlwaysRelevant).ToHashSet();

                // Include any errors that relate to client-only types
                foreach (var errorNode in val)
                {
                    if (ShouldIncludeFieldError(errorNode, serverTypes, serverReflection, serverSerialization))
                        newErrors.Add(errorNode);
                }

                if (newErrors.Count == 0)
                    continue;

                if (yamlErrors.TryGetValue(key, out var errors))
                    errors.UnionWith(newErrors);
                else
                    yamlErrors[key] = newErrors;
            }

            // Finally, combine the prototype ID field errors.
            var fieldErrors = serverErrors.FieldErrors
                .Concat(clientErrors.FieldErrors)
                .Distinct()
                .ToList();

            return (yamlErrors, fieldErrors);
        }

        private static Assembly[] GetAssemblies(RobustIntegrationTest.IntegrationInstance instance)
        {
            var reflection = instance.ResolveDependency<IReflectionManager>();
            return reflection.Assemblies.ToArray();
        }

        private static bool ShouldIncludeFieldError(ErrorNode error,
            Dictionary<string, HashSet<Type>> otherTypes,
            IReflectionManager otherReflection,
            ISerializationManager otherSerialization)
        {
            if (error is not FieldNotFoundErrorNode fieldError)
                return false;

            // If the other side does not have any types with the given name,
            // we assume it to be a valid field not found error
            if (!otherTypes.TryGetValue(fieldError.FieldType.Name, out var otherNamedTypes))
                return true;

            // For ThrusterComponent, which only has Component as a common base type, Sloth please help me
            var fieldName = ((ValueDataNode) error.Node).Value;
            if (fieldError.FieldType.IsAssignableTo(typeof(Component)))
            {
                foreach (var type in otherNamedTypes)
                {
                    if (FoundInDerivedTypes(type))
                        return false;
                }
            }

            return !FoundInDerivedTypes(fieldError.FieldType);

            bool FoundInDerivedTypes(Type type)
            {
                // For SharedAmeControllerComponent, which is the last legacy usage left of IComponentFactory.RegisterClass
                // I hate it here
                var baseType = type;
                while (baseType != null)
                {
                    // Sanity check so we don't loop 10 thousand child types
                    if (baseType == typeof(object) || baseType == typeof(Component))
                        break;

                    foreach (var child in otherReflection.GetAllChildren(baseType, true))
                    {
                        // If the other side's derived type has a data field with this name
                        // we assume the field not found error to be invalid
                        if (otherSerialization.TryGetVariableType(child, fieldName, out _))
                            return true;
                    }

                    baseType = baseType.BaseType;
                }

                return false;
            }
        }
    }
}
