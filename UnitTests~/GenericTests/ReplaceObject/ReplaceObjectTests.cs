using System;
using System.Linq;
using nadena.dev.modular_avatar.animation;
using nadena.dev.modular_avatar.core;
using nadena.dev.modular_avatar.core.editor;
using nadena.dev.modular_avatar.editor.ErrorReporting;
using nadena.dev.ndmf;
using nadena.dev.ndmf.animator;
using NUnit.Framework;
using UnityEngine;

namespace nadena.dev.modular_avatar.test.Tests.ReplaceObject
{
    public class ReplaceObjectTests : TestBase
    {
        private ObjectPathRemapper pathMappings;
    
        void Process(GameObject root)
        {
            var buildContext = new nadena.dev.ndmf.BuildContext(root, null);
            pathMappings = buildContext.ActivateExtensionContextRecursive<AnimatorServicesContext>().ObjectPathRemapper;
            new ReplaceObjectPass(buildContext).Process();
        }
    
        [Test]
        public void smokeTest()
        {
            var root = CreateRoot("root");
            var replacee = CreateChild(root, "replacee");
            var replacement = CreateChild(root, "replacement");
    
            replacee.AddComponent<SphereCollider>();
            replacement.AddComponent<BoxCollider>();
    
            var replaceObject = root.AddComponent<ModularAvatarReplaceObject>();
            replaceObject.targetObject.referencePath = RuntimeUtil.AvatarRootPath(replacee);
    
            Process(root);
    
            Assert.AreEqual(1, root.transform.childCount);
            Assert.AreEqual(root.transform.GetChild(0).gameObject, replacement);
            //Assert.AreEqual(replacement.name, "replacee");
            Assert.IsTrue(replacee == null);
    
            Assert.NotNull(replacement.GetComponent<BoxCollider>());
            Assert.IsNull(root.GetComponentInChildren<SphereCollider>());
        }
    
        public class TestComponent : MonoBehaviour
        {
            public Transform transformRef;
            public GameObject gameObjectRef;
            public BoxCollider memberRef;
            public BoxCollider secondMemberRef;
            public SphereCollider lostRef;
            public Transform rootRef;
        }
    
        [Test]
        public void rewritesReferences()
        {
            var root = CreateRoot("root");
            var replacee = CreateChild(root, "replacee");
            var replacement = CreateChild(root, "replacement");
            var reference = CreateChild(root, "reference");
    
            var testComponent = reference.AddComponent<TestComponent>();
            testComponent.transformRef = replacee.transform;
            testComponent.gameObjectRef = replacee;
            testComponent.memberRef = replacee.AddComponent<BoxCollider>();
            testComponent.secondMemberRef = replacee.AddComponent<BoxCollider>();
            testComponent.lostRef = replacee.AddComponent<SphereCollider>();
            testComponent.rootRef = root.transform;
    
            var newBoxCollider1 = replacement.AddComponent<BoxCollider>();
            var newBoxCollider2 = replacement.AddComponent<BoxCollider>();
            newBoxCollider1.center = Vector3.up; // just to make it easier to observe in the debugger
            newBoxCollider2.center = Vector3.up * 2;
    
            var replaceObject = replacement.AddComponent<ModularAvatarReplaceObject>();
            replaceObject.targetObject.Set(replacee);
    
            Process(root);
    
            Assert.AreEqual(2, root.transform.childCount);
            Assert.AreEqual(root.transform.GetChild(0).gameObject, replacement);
            Assert.AreEqual(testComponent.transformRef, replacement.transform);
            Assert.AreEqual(testComponent.gameObjectRef, replacement);
            Assert.AreEqual(testComponent.memberRef, newBoxCollider1);
            Assert.AreEqual(testComponent.secondMemberRef, newBoxCollider2);
            Assert.AreEqual(testComponent.lostRef, null);
            Assert.AreEqual(testComponent.rootRef, root.transform);
        }
    
        // Test: disallow replacing parent of replacee
        [Test]
        public void disallowReplacingParent()
        {
            var root = CreateRoot("root");
            var replacee = CreateChild(root, "replacee");
            var replacement = CreateChild(root, "replacement");
    
            var replaceObject = replacement.AddComponent<ModularAvatarReplaceObject>();
            replaceObject.targetObject.Set(root);
    
            var errors = ErrorReport.CaptureErrors(() =>
            {
                Process(root);
            });
            
            Assert.IsTrue(errors.Any(e => e.TheError.Severity == ErrorSeverity.Error));
        }

        [Test]
        public void RejectsReplacingInactiveAncestor()
        {
            var root = CreateRoot("root");
            var ancestor = CreateChild(root, "ancestor");
            var replacement = CreateChild(ancestor, "replacement");
            replacement.AddComponent<ModularAvatarReplaceObject>().targetObject.Set(ancestor);
            ancestor.SetActive(false);

            var errors = ErrorReport.CaptureErrors(() => Process(root));

            Assert.That(errors.Select(e => (e.TheError as SimpleError)?.TitleKey),
                Is.EqualTo(new[] { "error.replace_object.parent_of_target" }));
            Assert.IsTrue(ancestor != null);
            Assert.IsTrue(replacement == null);
        }

        [Test]
        public void ContinuesAfterInvalidReplacementDestroysNestedReplacement()
        {
            var root = CreateRoot("root");
            var replacee = CreateChild(root, "replacee");
            var invalid = CreateChild(root, "invalid replacement");
            var nested = CreateChild(invalid, "nested replacement");
            var valid = CreateChild(root, "valid replacement");
            invalid.AddComponent<ModularAvatarReplaceObject>();
            nested.AddComponent<ModularAvatarReplaceObject>().targetObject.Set(replacee);
            valid.AddComponent<ModularAvatarReplaceObject>().targetObject.Set(replacee);
            var reference = root.AddComponent<TestComponent>();
            reference.gameObjectRef = replacee;

            var errors = ErrorReport.CaptureErrors(() => Process(root));

            Assert.That(errors.Select(e => (e.TheError as SimpleError)?.TitleKey),
                Is.EqualTo(new[] { "error.replace_object.null_target" }));
            Assert.IsTrue(replacee == null);
            Assert.AreEqual(valid, reference.gameObjectRef);
            Assert.AreEqual(valid.transform, root.transform.GetChild(0));
        }

        [Test]
        public void RewritesReferencesWhenReplaceeHasMissingScript()
        {
            var root = CreateRoot("root");
            var replacee = CreatePrefab("MissingScript.prefab");
            replacee.transform.SetParent(root.transform);
            var replacement = CreateChild(root, "replacement");
            replacement.AddComponent<ModularAvatarReplaceObject>().targetObject.Set(replacee);
            var reference = root.AddComponent<TestComponent>();
            reference.gameObjectRef = replacee;
            reference.transformRef = replacee.transform;

            Assert.That(UnityEditor.GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(replacee), Is.EqualTo(1));

            Process(root);

            Assert.IsTrue(replacee == null);
            Assert.AreEqual(replacement, reference.gameObjectRef);
            Assert.AreEqual(replacement.transform, reference.transformRef);
        }
    
        [Test]
        public void abortWhenTargetNull()
        {
            var root = CreateRoot("root");
            var replacee = CreateChild(root, "replacee");
            var replacement = CreateChild(root, "replacement");
    
            var replaceObject = replacement.AddComponent<ModularAvatarReplaceObject>();
            replaceObject.targetObject.Set(null);
            
            var errors = ErrorReport.CaptureErrors(() =>
            {
                Process(root);
            });
            
            Assert.IsTrue(errors.Any(e => e.TheError.Severity == ErrorSeverity.Error));
        }
    
        // Test: child object handling
        [Test]
        public void preservesExistingChildObjects()
        {
            var root = CreateRoot("root");
            var replacee = CreateChild(root, "replacee");
            var replacement = CreateChild(root, "replacement");
    
            var child1 = CreateChild(replacee, "child1");
            var child2 = CreateChild(replacement, "child2");
    
            var replaceObject = replacement.AddComponent<ModularAvatarReplaceObject>();
            replaceObject.targetObject.Set(replacee);
    
            Process(root);
    
            Assert.AreEqual(1, root.transform.childCount);
            Assert.AreEqual(replacement.transform, child1.transform.parent);
            Assert.AreEqual(replacement.transform, child2.transform.parent);
        }
    
        // Test: PathMappings
        [Test]
        public void updatesPathMappings()
        {
            var root = CreateRoot("root");
            var replacee = CreateChild(root, "replacee");
            var replacement = CreateChild(root, "replacement");
    
            var replaceObject = replacement.AddComponent<ModularAvatarReplaceObject>();
            replaceObject.targetObject.Set(replacee);
    
            Process(root);
    
            Assert.AreEqual("replacement", pathMappings.GetVirtualPathForObject(pathMappings.GetObjectForPath("replacee")!));
        }
    }
}