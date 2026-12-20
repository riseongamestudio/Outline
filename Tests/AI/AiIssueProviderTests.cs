using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RiseOn.Core.Editor;
using RiseOn.Outline.Editor;
using UnityEditor;

namespace RiseOn.Outline.AI.Tests {
    public sealed class AiIssueProviderTests {
        [TestCase("{}")]
        [TestCase("{\"rendererPath\":\"Packages/fake.asset\"}")]
        [TestCase("{\"rendererPath\":\"Assets/../Bad.asset\"}")]
        [TestCase("{\"rendererPath\":\"Assets//Bad.asset\"}")]
        [TestCase("{\"rendererPath\":\"Assets/Bad.asset\",\"force\":true}")]
        public void InvalidRendererPathIsRejectedBeforeLookup(string input) {
            Assert.Throws<ArgumentException>(() => IssueService.Preview(OutlineSetupAction.Feature, input));
        }

        [Test]
        public void ResourcesDoesNotAcceptAnArbitraryDestination() {
            Assert.Throws<ArgumentException>(() => IssueService.Preview(OutlineSetupAction.Resources, "{\"path\":\"Assets/Other.asset\"}"));
        }

        const string Private = "private-renderer-name/path/identifier exception details";
        static SettingsIssue Issue(string subject = "setup", BuildTarget target = BuildTarget.NoTarget, bool blocking = false) =>
            new SettingsIssue(target, blocking, Private, "Private UI", () => throw new Exception("Callback must never run"))
                .WithIdentity("setup-test", subject, "Safe actionable setup message.");

        [Test]
        public void ProjectionPreservesUiAndExportsNoCallbacksOrEdits() {
            var issue = Issue(); var callback = issue.Fix;
            var result = OutlineIssueProvider.Project(new[] { issue }).Single();
            Assert.That(issue.Message, Is.EqualTo(Private));
            Assert.That(issue.Fix, Is.SameAs(callback));
            Assert.That(issue.FixLabel, Is.EqualTo("Private UI"));
            Assert.That(result.message, Is.EqualTo("Safe actionable setup message."));
            Assert.That(result.id, Does.StartWith("outline/setup-test/"));
            Assert.That(result.edit, Is.Null);
            Assert.That(result.fixes, Is.Empty);
            Assert.That(result.scope, Is.EqualTo("settings"));
            Assert.That(result.target, Is.EqualTo("all"));
            Assert.That(result.severity, Is.EqualTo(IssueSeverity.Warning));
            Assert.That(result.blocking, Is.False);
        }

        [TestCase(BuildTarget.NoTarget, false, IssueSeverity.Warning, "settings", "all")]
        [TestCase(BuildTarget.Android, true, IssueSeverity.Error, "build", "Android")]
        [TestCase(BuildTarget.iOS, false, IssueSeverity.Warning, "build", "iOS")]
        public void ProjectionPreservesTargetSeverityAndScope(BuildTarget target, bool blocking, IssueSeverity severity, string scope, string platform) {
            var issue = Issue(target: target, blocking: blocking);
            var result = OutlineIssueProvider.Project(new[] { issue }).Single();
            Assert.That(result.target, Is.EqualTo(platform));
            Assert.That(result.blocking, Is.EqualTo(blocking));
            Assert.That(result.scope, Is.EqualTo(scope));
            Assert.That(result.severity, Is.EqualTo(severity));
            Assert.That(issue.Target, Is.EqualTo(target));
        }

        [Test]
        public void StableOpaqueSubjectsStayDistinctAcrossOrderingAndRepeatQueries() {
            var a = SettingsIssueIdentity.HashSubject(Private + "a");
            var b = SettingsIssueIdentity.HashSubject(Private + "b");
            Assert.That(a, Does.Match("^[a-f0-9]{64}$"));
            var first = OutlineIssueProvider.Project(new[] { Issue(a), Issue(b), Issue(a) });
            var second = OutlineIssueProvider.Project(new[] { Issue(b), Issue(a) });
            Assert.That(first.Length, Is.EqualTo(2));
            Assert.That(first.Select(x => x.id), Is.EquivalentTo(second.Select(x => x.id)));
            Assert.That(first.Select(x => x.subject), Is.EquivalentTo(new[] { a, b }));
            Assert.That(first.All(x => !x.id.Contains("private") && !x.message.Contains("private")), Is.True);
        }

        [Test]
        public void EmptyValidatorIsAnEmptyReadOnlyResult() {
            Assert.That(OutlineIssueProvider.Project(Array.Empty<SettingsIssue>()), Is.Empty);
            Assert.That(typeof(OutlineIssueProvider).GetInterfaces(), Is.EquivalentTo(new[] { typeof(IIssueProvider) }));
        }

        [Test]
        public void PreviewCannotInvokeASetupCallback() {
            Assert.That(IssueService.DescribeActions("outline").Select(x => x.id), Is.EquivalentTo(new[] { OutlineSetupAction.Resources, OutlineSetupAction.Feature }));
            var error = Assert.Throws<ArgumentException>(() => IssueService.Preview("outline.setup.fix", "{}"));
            Assert.That(error.Message, Is.EqualTo("Unknown action: outline.setup.fix"));
            Assert.That(IssueService.DescribeActions("outline").Select(x => x.id), Is.EquivalentTo(new[] { OutlineSetupAction.Resources, OutlineSetupAction.Feature }));
        }

        static IEnumerable<SettingsIssue> FailingValidator() {
            yield return Issue();
            throw new InvalidOperationException(Private);
        }
        [Test]
        public void DeferredFailureIsEagerSanitizedAndDoesNotReturnPartialSuccess() {
            var error = Assert.Throws<InvalidOperationException>(() => OutlineIssueProvider.Project(FailingValidator()));
            Assert.That(error.Message, Is.EqualTo("Outline setup diagnostics could not be collected."));
            Assert.That(error.InnerException, Is.Null);
            Assert.That(error.ToString(), Does.Not.Contain(Private));
        }
        [Test]
        public void UntaggedIssueCannotExportPrivateUiMessage() {
            var error = Assert.Throws<InvalidOperationException>(() => OutlineIssueProvider.Project(new[] { new SettingsIssue(BuildTarget.NoTarget, false, Private) }));
            Assert.That(error.InnerException, Is.Null);
            Assert.That(error.ToString(), Does.Not.Contain(Private));
        }
        [Test]
        public void ConflictingIdentityFailsWithoutLeakingSubjects() {
            var subject = SettingsIssueIdentity.HashSubject(Private);
            var a = Issue(subject);
            var b = new SettingsIssue(BuildTarget.NoTarget, true, Private).WithIdentity("setup-test", subject, "Different safe message.");
            var error = Assert.Throws<InvalidOperationException>(() => OutlineIssueProvider.Project(new[] { a, b }));
            Assert.That(error.ToString(), Does.Not.Contain(subject));
            Assert.That(error.ToString(), Does.Not.Contain(Private));
        }

        [Test, Category("UnityRequired")]
        public void CurrentValidatorCollectIsRepeatableWithExplicitActions() {
            var provider = new OutlineIssueProvider();
            var first = provider.Collect(new IssueCollectContext(BuildTarget.Android)).ToArray();
            var second = provider.Collect(new IssueCollectContext(BuildTarget.iOS)).ToArray();
            Assert.That(first.Select(x => x.id), Is.EquivalentTo(second.Select(x => x.id)));
            Assert.That(first.All(x => x.target == "all" && x.scope == "settings" && !x.blocking && x.severity == IssueSeverity.Warning && x.edit == null && x.fixes.Count == 0), Is.True);
            Assert.That(IssueService.DescribeActions("outline").Select(x => x.id), Is.EquivalentTo(new[] { OutlineSetupAction.Resources, OutlineSetupAction.Feature }));
        }
    }
}