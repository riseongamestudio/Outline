using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using RiseOn.Core.Editor;
using UnityEditor;

[assembly: InternalsVisibleTo("RiseOn.Outline.AI.Tests")]
namespace RiseOn.Outline.Editor {
    [InitializeOnLoad]
    internal static class OutlineIssueProviderRegistration {
        static OutlineIssueProviderRegistration() {
            ProviderRegistry.Register(new OutlineIssueProvider());
            ProviderRegistry.Register<EmptyActionInput>(new OutlineSetupAction(OutlineSetupAction.Resources));
            ProviderRegistry.Register<OutlineRendererInput>(new OutlineSetupAction(OutlineSetupAction.Feature));
        }
    }

    /// <summary>Projects setup diagnostics without exporting UI callbacks.</summary>
    internal sealed class OutlineIssueProvider : IIssueProvider {
        public string Id => "outline";
        public string DisplayName => "RiseOn Outline";
        public IEnumerable<IssueDescriptor> Collect(IssueCollectContext context) {
            try { return Project(OutlineSettings.Issues()); }
            catch (Exception) { throw new InvalidOperationException("Outline setup diagnostics could not be collected."); }
        }

        // Eager enumeration prevents deferred validator errors from escaping to Core with private text.
        internal static IssueDescriptor[] Project(IEnumerable<SettingsIssue> issues) {
            try { return SettingsIssueProjection.Merge(issues.Select(issue => SettingsIssueProjection.Describe("outline", issue))); }
            catch (Exception) { throw new InvalidOperationException("Outline setup diagnostics could not be collected."); }
        }
    }
}