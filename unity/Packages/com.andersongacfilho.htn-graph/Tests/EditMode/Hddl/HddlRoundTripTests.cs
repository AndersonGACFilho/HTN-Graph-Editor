namespace HtnGraph.Tests.Hddl
{
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Hddl;
    using NUnit.Framework;
    using static HddlTestDomains;

    /// <summary>Tests of export, import and export again.</summary>
    public class HddlRoundTripTests
    {
        /// <summary>Ids, Compound order and Method order survive.</summary>
        [Test]
        public void RoundTrip_AllDataForms_PreservesIds()
        {
            Assert.That(Ids(RoundTrip()), Is.EqualTo(Ids(Rich())));
        }

        /// <summary>Named constraints, preconditions and invariants survive.</summary>
        [Test]
        public void RoundTrip_AllDataForms_PreservesConstraints()
        {
            Assert.That(Constraints(RoundTrip()), Is.EqualTo(Constraints(Rich())));
        }

        /// <summary>Effect sets survive with types, operators, values and defaults.</summary>
        [Test]
        public void RoundTrip_AllDataForms_PreservesEffectSets()
        {
            Assert.That(EffectSets(RoundTrip()), Is.EqualTo(EffectSets(Rich())));
        }

        /// <summary>Subtasks keep their order.</summary>
        [Test]
        public void RoundTrip_AllDataForms_PreservesSubtaskOrder()
        {
            Assert.That(Subtasks(RoundTrip()), Is.EqualTo(Subtasks(Rich())));
        }

        /// <summary>Exporting the imported domain gives the same text.</summary>
        [Test]
        public void RoundTrip_AllDataForms_ReexportsIdenticalText()
        {
            Assert.That(new HddlExporter().ExportDomain(RoundTrip()).Text, Is.EqualTo(new HddlExporter().ExportDomain(Rich()).Text));
        }

        private static HtnGraph.Domain.Domain RoundTrip()
        {
            return new HddlImporter().ImportDomain(new HddlExporter().ExportDomain(Rich()).Text).Domain;
        }

        private static List<string> Ids(HtnGraph.Domain.Domain domain)
        {
            return domain.Compounds.Select(c => c.Id + ":" + c.Name + ":" + c.IsBehavior)
                .Concat(domain.Methods.Select(m => m.Id + ":" + m.Name))
                .Concat(domain.Primitives.OrderBy(p => p.Id, System.StringComparer.Ordinal).Select(p => p.Id + ":" + p.Name + ":" + p.ActionId))
                .ToList();
        }

        private static List<string> Constraints(HtnGraph.Domain.Domain domain)
        {
            return domain.Methods.SelectMany(m => m.Preconditions.Concat(m.Invariants).Select(c => m.Id + HddlCommentJson.Constraint(c)))
                .Concat(domain.Primitives.OrderBy(p => p.Id, System.StringComparer.Ordinal).SelectMany(p => p.Preconditions.Select(c => p.Id + HddlCommentJson.Constraint(c))))
                .ToList();
        }

        private static List<string> EffectSets(HtnGraph.Domain.Domain domain)
        {
            return domain.Primitives.OrderBy(p => p.Id, System.StringComparer.Ordinal).SelectMany(p => p.Effects.Select(e => p.Id + HddlCommentJson.EffectSet(e))).ToList();
        }

        private static List<string> Subtasks(HtnGraph.Domain.Domain domain)
        {
            return domain.Methods.Select(m => m.Id + ":" + string.Join(",", m.Subtasks.Select(s => s.Id))).ToList();
        }
    }
}
