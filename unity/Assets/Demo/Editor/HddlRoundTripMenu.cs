namespace HtnGraph.Demo.Editor
{
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using HtnGraph.Domain;
    using HtnGraph.Hddl;
    using HtnGraph.World;
    using UnityEditor;
    using UnityEngine;

    /// <summary>Exports the courier domain and a problem as HDDL, imports both back and checks the round trip (#40).</summary>
    public static class HddlRoundTripMenu
    {
        /// <summary>Folder of the generated samples.</summary>
        public const string Folder = "Assets/Demo/Hddl";

        /// <summary>Path of the courier domain source asset.</summary>
        public const string DomainAssetPath = "Assets/Demo/Domains/Courier Domain.asset";

        /// <summary>Runs the round trip from the menu.</summary>
        [MenuItem("Tools/HTN Graph Demo/HDDL Round Trip")]
        public static void RunFromMenu()
        {
            Run();
        }

        /// <summary>Writes courier.hddl and courier-problem.hddl, logs the loss and import reports and the check.</summary>
        /// <returns>The exported domain text, or null when the round trip could not run.</returns>
        public static string Run()
        {
            var source = AssetDatabase.LoadAssetAtPath<CourierDomainSource>(DomainAssetPath);
            if (source == null || source.Domain == null)
            {
                Debug.LogError("[HTN Demo] HDDL round trip: no courier domain at '" + DomainAssetPath + "'.");
                return null;
            }

            var domain = source.Domain;
            var exporter = new HddlExporter();
            var domainExport = exporter.ExportDomain(domain);
            if (!domainExport.Succeeded)
            {
                Debug.LogError("[HTN Demo] HDDL round trip: the courier domain failed validation:\n" + string.Join("\n", domainExport.Validation.Issues.Select(i => i.Message)));
                return null;
            }

            var problemExport = exporter.ExportProblem(domain, "courier-problem", new[] { source.FindCompoundTask("deliver") }, InitialFacts());
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, "courier.hddl"), domainExport.Text);
            File.WriteAllText(Path.Combine(Folder, "courier-problem.hddl"), problemExport.Text);
            AssetDatabase.Refresh();
            Debug.Log("[HTN Demo] HDDL export losses:\n" + domainExport.Losses.ToText() + problemExport.Losses.ToText());

            var importer = new HddlImporter();
            var imported = importer.ImportDomain(domainExport.Text);
            var problem = importer.ImportProblem(problemExport.Text, imported);
            Debug.Log("[HTN Demo] HDDL import report:\n" + string.Join("\n", imported.Report.Issues.Concat(problem.Report.Issues).Select(i => i.Severity + " " + i.Code + ": " + i.Message)));
            var difference = imported.Domain == null ? "the imported domain failed" : FirstDifference(domain, imported.Domain);
            if (difference == null)
            {
                Debug.Log("[HTN Demo] Round trip OK");
            }
            else
            {
                Debug.LogError("[HTN Demo] Round trip differs: " + difference);
            }

            return domainExport.Text;
        }

        /// <summary>Facts the courier scenes start with.</summary>
        /// <returns>A new state.</returns>
        public static WorldState InitialFacts()
        {
            var state = new WorldState();
            state.Set(CourierFacts.Battery, 100.0);
            state.Set(CourierFacts.DoorAOpen, true);
            state.Set(CourierFacts.AreaCalm, true);
            state.Set(CourierFacts.HasCrate, false);
            state.Set(CourierFacts.TimeSpent, 0);
            state.Set(CourierFacts.RiskTaken, 0);
            state.Set(CourierFacts.Delivered, 0);
            return state;
        }

        /// <summary>The first difference in ids, Method order, effect sets or action ids; null when equal.</summary>
        /// <param name="original">The code domain.</param>
        /// <param name="imported">The imported domain.</param>
        /// <returns>A description, or null.</returns>
        public static string FirstDifference(Domain original, Domain imported)
        {
            var checks = new (string What, IEnumerable<string> Original, IEnumerable<string> Imported)[]
            {
                ("compound ids", original.Compounds.Select(c => c.Id), imported.Compounds.Select(c => c.Id)),
                ("method order", original.Methods.Select(m => m.Id), imported.Methods.Select(m => m.Id)),
                ("action ids", Primitives(original).Select(p => p.Id + "=" + p.ActionId), Primitives(imported).Select(p => p.Id + "=" + p.ActionId)),
                ("effect sets", Primitives(original).SelectMany(p => p.Effects.Select(e => p.Id + ":" + Describe(e))), Primitives(imported).SelectMany(p => p.Effects.Select(e => p.Id + ":" + Describe(e)))),
            };
            foreach (var (what, left, right) in checks)
            {
                var a = left.ToList();
                var b = right.ToList();
                var index = Enumerable.Range(0, System.Math.Max(a.Count, b.Count)).FirstOrDefault(i => i >= a.Count || i >= b.Count || a[i] != b[i]);
                if (a.Count != b.Count || !a.SequenceEqual(b))
                {
                    return what + " at " + index + ": '" + (index < a.Count ? a[index] : "-") + "' vs '" + (index < b.Count ? b[index] : "-") + "'";
                }
            }

            return null;
        }

        private static IEnumerable<PrimitiveTask> Primitives(Domain domain)
        {
            return domain.Primitives.OrderBy(p => p.Id, System.StringComparer.Ordinal);
        }

        private static string Describe(HtnGraph.Effects.EffectSet set)
        {
            return set.Name + "/" + set.Type + "[" + string.Join(", ", set.Effects.Select(e => e.Key + " " + e.Operator + " " + e.Value + " (" + (e.Default?.ToString() ?? "-") + ")")) + "]";
        }
    }
}
