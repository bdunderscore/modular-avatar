using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using nadena.dev.modular_avatar.test.Tests;
using nadena.dev.modular_avatar.core.editor.rc;
using nadena.dev.modular_avatar.core.editor.rc.Actions;
using nadena.dev.modular_avatar.core.editor.rc.Conditions;
using nadena.dev.modular_avatar.core.editor.rc.Graph;
using nadena.dev.modular_avatar.core.editor.rc.Transformations;
using nadena.dev.modular_avatar.core.editor;
using nadena.dev.ndmf.animator;
using NUnit.Framework;
using UnityEngine;
using UnityEditor;

namespace nadena.dev.modular_avatar.test.ReactiveComponentIL
{
    public class ILBuildIntegrationTests : TestBase
    {
        private nadena.dev.ndmf.BuildContext _context;
        private UnityBlendTreeBackend _blendTreeBackend;
        private GameObject _root;
        private AnimatorServicesContext _asc;
        private VirtualAnimatorController _vac;
    
        [SetUp]
        public override void Setup()
        {
            base.Setup();
    
            _root = CreateRoot("root");
            var bc = CreateContext(_root);
            _context = bc;
            _asc = bc.ActivateExtensionContextRecursive<AnimatorServicesContext>();
            _vac = VirtualAnimatorController.Create(_asc.ControllerContext.CloneContext);
            _blendTreeBackend = new UnityBlendTreeBackend(bc, _vac);
        }
        private void Build(ReactionGraph graph)
        {
            _blendTreeBackend.PreprocessGraph(graph);
            ILBuild.Simplify(graph);
            _blendTreeBackend.Build(graph);
        }
    
    
        [Test]
        public void Build_InactiveObjectDrivenActiveByAlwaysOnNode_StartsActive()
        {
            // End-to-end regression for the pipeline-ordering bug:
            // AssignInitialStates.ProcessGraph was called before ConvertToInternalParametersTransform,
            // so the fixpoint saw no DriveInternalParameter effects and was a complete no-op.
            // Object A is inactive in the scene (activeSelf=false), but an always-on node drives
            // it active. After the staged pipeline runs the ObjActive/A parameter must be 1, not 0.
            var objA = CreateChild(_root, "A");
            objA.SetActive(false);
    
            var graph = new ReactionGraph();
            graph.AddNode(new ReactionNode(new Constant(true), new DriveActiveState(objA, true)));
    
            Build(graph);
    
            Assert.IsTrue(objA.activeSelf,
                "SetBaseState must call Target.SetActive(true) — A is always driven active");
            Assert.IsFalse(_vac.Parameters.Keys.Any(k => k.Contains("ObjActive/A")),
                "ObjActive/A is not used as a condition so it must be cleaned up as an orphan");
        }
    
        [Test]
        public void Build_InactiveObjectDrivenActiveByAlwaysOnNode_ObservedObjActiveStartsActive()
        {
            var objA = CreateChild(_root, "A");
            objA.SetActive(false);
            var objB = CreateChild(_root, "B");
            objB.SetActive(false);
    
            // ForwardObjectActiveDriversTransform forwards ObjectActiveState expressions with at
            // most two drivers. Three drivers keep ObjActive/A observable through the downstream
            // rule. Use initially-false external conditions rather than Constant(false), since
            // boolean simplification may remove constant driver nodes.
    
            var graph = new ReactionGraph();
            graph.Parameters.EnsureParameter("FalseDriver1", 0f);
            graph.Parameters.EnsureParameter("FalseDriver2", 0f);
            graph.AddNode(new ReactionNode(new Constant(true), new DriveActiveState(objA, true)));
            graph.AddNode(new ReactionNode(
                new ParameterExpression(
                    "FalseDriver1", 0.5f, ParameterExpression.ConditionMode.GreaterThan),
                new DriveActiveState(objA, false)
            ));
            graph.AddNode(new ReactionNode(
                new ParameterExpression(
                    "FalseDriver2", 0.5f, ParameterExpression.ConditionMode.GreaterThan),
                new DriveActiveState(objA, false)
            ));
            graph.AddNode(new ReactionNode(
                new ObjectActiveState(objA, ObjectActiveState.State.Active),
                new DriveActiveState(objB, true)
            ));
    
            Build(graph);
    
            var objActiveAName = _vac.Parameters.Keys.Single(key => key.Contains("ObjActive/A"));
            Assert.AreEqual(1f, _vac.Parameters[objActiveAName].defaultFloat,
                "The observed ObjActive/A parameter must start from A's computed active state");
            Assert.AreEqual(1f, graph.Parameters.GetParameterInitialValue(objActiveAName));
            Assert.IsTrue(objA.activeSelf);
            Assert.IsTrue(objB.activeSelf,
                "The downstream observer must see A's computed initial active state");
        }

        [Test]
        public void Build_ObservedDrivenFlag_UsesBaseClipToReset()
        {
            var target = CreateChild(_root, "target");
            var observer = CreateChild(_root, "observer");
            observer.SetActive(false);
            var graph = new ReactionGraph();

            // Three drivers keep NotDriven from being inlined.
            for (var i = 0; i < 3; i++)
            {
                var parameter = $"Driver{i}";
                graph.Parameters.EnsureParameter(parameter, i == 0 ? 1f : 0f);
                graph.AddNode(new ReactionNode(new ParameterExpression(parameter),
                    new DriveActiveState(target, i != 0)));
            }
            graph.AddNode(new ReactionNode(new ObjectActiveState(target, ObjectActiveState.State.NotDriven),
                new DriveActiveState(observer, true)));

            Build(graph);

            var flag = _vac.Parameters.Keys.Single(name => name.Contains("ObjDriven/target"));
            Assert.AreEqual(1f, _vac.Parameters[flag].defaultFloat);
            Assert.IsFalse(observer.activeSelf);
            var binding = EditorCurveBinding.FloatCurve("", typeof(Animator), flag);
            Assert.AreEqual(0f, _blendTreeBackend.BaseLayerClip.GetFloatCurve(binding)?.Evaluate(0f));
            var effectCurves = _vac.Layers
                .Where(layer => layer.Name.StartsWith(UnityBlendTreeBackend.EffectLayerPrefix, System.StringComparison.Ordinal))
                .SelectMany(layer => layer.StateMachine.AllStates())
                .Select(state => state.Motion).OfType<VirtualClip>()
                .Select(clip => clip.GetFloatCurve(binding)).Where(curve => curve != null).ToList();
            Assert.That(effectCurves, Is.Not.Empty);
            Assert.That(effectCurves.All(curve => curve.Evaluate(0f) == 1f), Is.True,
                "Only the base clip should reset the driven flag.");

            var animator = _root.GetComponent<Animator>() ?? _root.AddComponent<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _asc.ControllerContext.Controllers[animator] = _vac;
            AddLayer(int.MinValue, "Base", _blendTreeBackend.BaseLayerTree);
            if (_blendTreeBackend.HasApplyTreeWork)
                AddLayer(1, "Apply", _blendTreeBackend.RootTree);
            _context.DeactivateAllExtensionContexts();
            animator.Rebind();

            AssertDrivenState(true);
            animator.SetFloat("Driver1", 1f);
            animator.SetFloat("Driver0", 0f);
            AssertDrivenState(true);
            animator.SetFloat("Driver1", 0f);
            AssertDrivenState(false);
            animator.SetFloat("Driver2", 1f);
            AssertDrivenState(true);

            void AddLayer(int priority, string name, VirtualMotion motion)
            {
                var layer = _vac.AddLayer(new LayerPriority(priority), name);
                layer.DefaultWeight = 1f;
                layer.StateMachine.DefaultState = layer.StateMachine.AddState(name, motion: motion);
            }

            void AssertDrivenState(bool driven)
            {
                // Allow delayed parameters and the observer to settle.
                for (var i = 0; i < 30; i++) animator.Update(1f / 60f);
                Assert.AreEqual(driven ? 1f : 0f, animator.GetFloat(flag));
                Assert.AreEqual(!driven, observer.activeSelf);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Build_InactiveShapeTargetResetsWhenAllDriversTurnOff(bool writeDefaults)
        {
            var target = CreateChild(_root, "target");
            target.SetActive(false);
            var renderer = CreateChild(_root, "body").AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = TrackObject(CreateBlendShapeMesh("shape"));
            renderer.SetBlendShapeWeight(0, 100f);

            var graph = new ReactionGraph();
            graph.Parameters.EnsureParameter("Activate", 1f);
            graph.Parameters.EnsureParameter("Deactivate1", 0f);
            graph.Parameters.EnsureParameter("Deactivate2", 0f);
            graph.AddNode(new ReactionNode(
                new ParameterExpression("Activate"),
                new DriveActiveState(target, true)
            ));
            graph.AddNode(new ReactionNode(
                new ParameterExpression("Deactivate1"),
                new DriveActiveState(target, false)
            ));
            graph.AddNode(new ReactionNode(
                new ParameterExpression("Deactivate2"),
                new DriveActiveState(target, false)
            ));
            graph.AddNode(new ReactionNode(
                new ObjectActiveState(target, ObjectActiveState.State.Active),
                new SetShapeKey(renderer, "shape", 0f)
            ));

            var writeDefaultsLayer = _vac.AddLayer(LayerPriority.Default, "Write defaults policy");
            var writeDefaultsState = writeDefaultsLayer.StateMachine.AddState(
                "Write defaults policy", motion: VirtualClip.Create("Write defaults policy"));
            writeDefaultsState.WriteDefaultValues = writeDefaults;
            writeDefaultsLayer.StateMachine.DefaultState = writeDefaultsState;

            Build(graph);

            var animator = _root.GetComponent<Animator>() ?? _root.AddComponent<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _asc.ControllerContext.Controllers[animator] = _vac;
            AddLayer(int.MinValue, "Base", _blendTreeBackend.BaseLayerTree);
            if (_blendTreeBackend.HasApplyTreeWork)
                AddLayer(1, "Apply", _blendTreeBackend.RootTree);
            _context.DeactivateAllExtensionContexts();
            animator.Rebind();

            AssertState(true, 0f);
            animator.SetFloat("Activate", 0f);
            AssertState(false, 100f);
            animator.SetFloat("Activate", 1f);
            AssertState(true, 0f);

            void AddLayer(int priority, string name, VirtualMotion motion)
            {
                var layer = _vac.AddLayer(new LayerPriority(priority), name);
                layer.DefaultWeight = 1f;
                layer.StateMachine.DefaultState = layer.StateMachine.AddState(name, motion: motion);
            }

            void AssertState(bool active, float weight)
            {
                for (var i = 0; i < 30; i++) animator.Update(1f / 60f);
                Assert.AreEqual(active, target.activeSelf);
                Assert.AreEqual(weight, renderer.GetBlendShapeWeight(0));
            }
        }

        private static Mesh CreateBlendShapeMesh(string shapeName)
        {
            var mesh = new Mesh
            {
                vertices = new[] { Vector3.zero, Vector3.right, Vector3.up },
                triangles = new[] { 0, 1, 2 },
            };
            mesh.AddBlendShapeFrame(shapeName, 100f, new Vector3[3], new Vector3[3], new Vector3[3]);
            return mesh;
        }
    
        [Test]
        public void Build_InactiveObjectDrivenByExternalParamWithDefault_StartsActive()
        {
            // Regression: ShapeToGraph must register the analyzer-supplied default once in the graph-owned
            // parameter registry so preprocessing can preserve P = 1.0.
            var objA = CreateChild(_root, "A");
            objA.SetActive(false);
    
            var pass = new ReactiveObjectPassV2(_context);
    
            var targetKey = new ObjectActiveTarget(objA);
            var condition = new ControlCondition
            {
                Parameter = "P",
                ParameterValueLo = 0.5f,
                ParameterValueHi = float.PositiveInfinity,
                InitialValue = 1.0f,
            };
            var rule = new ReactionRule(new DriveActiveState(objA, true));
            rule.ControllingConditions.Add(condition);
            var property = new AnimatedProperty(targetKey);
            property.actionGroups.Add(rule);
    
            var shapeToGraph = typeof(ReactiveObjectPassV2)
                .GetMethod("ShapeToGraph", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(shapeToGraph);
            var graph = shapeToGraph.Invoke(pass, new object[]
            {
                new Dictionary<object, AnimatedProperty> { [targetKey] = property }
            }) as ReactionGraph;
            Assert.IsNotNull(graph);
            Assert.AreEqual(condition.InitialValue, graph.Parameters.GetParameterInitialValue(condition.Parameter),
                "ShapeToGraph must preserve ControlCondition.InitialValue in the graph parameter registry");
    
            Build(graph);
    
            Assert.IsTrue(objA.activeSelf,
                "P=1.0 drives A active — SetBaseState must call Target.SetActive(true)");
            Assert.IsFalse(_vac.Parameters.Keys.Any(k => k.Contains("ObjActive/A")),
                "ObjActive/A is not used as a condition so it must be cleaned up as an orphan");
        }
    
        // ── SetBaseState / scene-state ordering ─────────────────────────────
        //
        // Intent (per spec):
        //   BaseLayerClip  = original activeSelf BEFORE RC correction (lets other FX layers
        //                    interact with the property when no RC effect is active)
        //   Scene object   = RC-evaluated initial state AFTER all rules are applied
        //                    (correct state when the animator is disabled by safety systems)
        //
        // DriveActiveState.SetBaseState handles both writes: it records activeSelf in
        // BaseLayerClip FIRST, then calls Target.SetActive(Active) when actionStartsActive=true.
        //
        // ObjActive/A is an orphan in these tests (nothing reads it as a condition), so
        // PruneOrphanedInternalParameters removes it from the VAC after the build.
    
        private float BaseLayerValue(GameObject obj)
        {
            var path = _blendTreeBackend.ObjectPathRemapper.GetVirtualPathForObject(obj);
            var curve = _blendTreeBackend.BaseLayerClip.GetFloatCurve(
                EditorCurveBinding.FloatCurve(path, typeof(GameObject), "m_IsActive"));
            Assert.IsNotNull(curve, $"BaseLayerClip must have a curve for {obj.name}.m_IsActive");
            return curve.Evaluate(0);
        }
    
        private ReactionGraph MakeDriveActiveGraph(GameObject obj, bool driveToActive, string paramName, float initialValue)
        {
            var graph = new ReactionGraph();
            graph.Parameters.EnsureParameter(paramName, initialValue);
            graph.AddNode(new ReactionNode(
                new ParameterExpression(paramName, 0.5f, ParameterExpression.ConditionMode.GreaterThan),
                new DriveActiveState(obj, driveToActive)
            ));
            return graph;
        }
    
        // Parameters: (sceneActive, pDefault, expectedSceneActiveAfterBuild, expectedBaseLayerValue)
        private static readonly object[] SetBaseStateCases =
        {
            // inactive scene, rule fires    → SetBaseState(true)  → scene set active, base=0
            new object[] { false, 1.0f, true,  0f },
            // active scene,   rule fires    → SetBaseState(true)  → scene stays active, base=1
            new object[] { true,  1.0f, true,  1f },
            // inactive scene, rule inactive → SetBaseState(false) → scene stays inactive, base=0
            new object[] { false, 0.0f, false, 0f },
            // active scene,   rule inactive → SetBaseState(false) → scene stays active, base=1
            new object[] { true,  0.0f, true,  1f },
        };
    
        [Test, TestCaseSource(nameof(SetBaseStateCases))]
        public void SetBaseState_CorrectlyRecordsOriginalStateAndUpdatesScene(
            bool sceneActive, float pDefault, bool expectedSceneActive, float expectedBaseLayer)
        {
            var objA = CreateChild(_root, "A");
            objA.SetActive(sceneActive);
    
            Build(MakeDriveActiveGraph(objA, true, "P", pDefault));
    
            Assert.AreEqual(expectedSceneActive, objA.activeSelf,
                "Scene object active state must match the RC-evaluated initial state");
            Assert.AreEqual(expectedBaseLayer, BaseLayerValue(objA),
                "BaseLayerClip must record the ORIGINAL activeSelf before any RC correction");
            Assert.IsFalse(_vac.Parameters.Keys.Any(k => k.Contains("ObjActive/A")),
                "ObjActive/A is orphaned (nothing reads it) and must be cleaned up");
        }
    
        [Test]
        public void Build_DelayParameters_InitializedFromExternalParamDefault()
        {
            // The three-branch producer and two-branch consumer each have one-frame
            // selection latency. Q therefore needs exactly one forwarding delay.
            var objA = CreateChild(_root, "A");
    
            var graph = new ReactionGraph();
            graph.Parameters.EnsureParameter("Q", 1.0f);
            var resultParam = graph.Parameters.AddParameter("result", 0);
    
            // Three source branches still select in one frame.
            graph.AddNode(new ReactionNode(
                new ParameterExpression("Q", 0.5f, ParameterExpression.ConditionMode.GreaterThan),
                new DriveInternalParameter(resultParam, true)
            ));
            graph.AddNode(new ReactionNode(
                new Constant(false),
                new DriveInternalParameter(resultParam, false)
            ));
            graph.AddNode(new ReactionNode(
                new Constant(false),
                new DriveInternalParameter(resultParam, true)
            ));

            // This condition consumes both result and Q.
            graph.AddNode(new ReactionNode(
                new AndNode(
                    new InternalParameterCondition(resultParam),
                    new ParameterExpression("Q", 0.5f, ParameterExpression.ConditionMode.GreaterThan)
                ),
                new DriveActiveState(objA, true)
            ));
            graph.AddNode(new ReactionNode(
                new Constant(false),
                new DriveActiveState(objA, false)
            ));
    
            Build(graph);
    
            var delayParams = _vac.Parameters.Keys
                .Where(AlignNodesTransform.IsDelayParam)
                .Where(k => AlignNodesTransform.DelayParamBaseName(k) == "Q")
                .ToList();
    
            Assert.That(delayParams, Is.EqualTo(new[] { AlignNodesTransform.DelayParamName("Q", 1) }));
            Assert.AreEqual(1.0f,
                graph.Parameters.GetParameterInitialValue(AlignNodesTransform.DelayParamName("Q", 1)));
        }
    
        // ── Non-orphan ObjActive tracking ────────────────────────────────────
        //
        // ForwardObjectActiveDriversTransform only forwards ObjectActiveState references
        // when driverCount ≤ 2. With 3 nodes driving A the reference is preserved, so
        // InternalParameterCondition("ObjActive/A") survives PruneUnused and the parameter
        // is kept in the VAC.
        //
        // 2×2 matrix: (A starts active/inactive) × (rule fires / doesn't fire)
        //
        //   ObjActive/A should always reflect A's ACTUAL active state:
        //   - When P=1 (rule fires): ObjActive/A=1, A set active by SetBaseState
        //   - When P=0, A inactive: ObjActive/A=0, A stays inactive
        //   - When P=0, A active: ObjActive/A=1 (A IS active initially)
    
        private static readonly object[] NonOrphanObjActiveCases =
        {
            // (aStartsActive, pDefault, expectedObjActiveA, expectedAActiveAfterBuild)
            new object[] { false, 0.0f, 0f, false },  // inactive, rule off → stays inactive
            new object[] { false, 1.0f, 1f, true  },  // inactive, rule on  → set active
            new object[] { true,  1.0f, 1f, true  },  // active,   rule on  → stays active
            new object[] { true,  0.0f, 1f, true  },  // active,   rule off → ObjActive/A seeded to 1
        };
    
        [Test, TestCaseSource(nameof(NonOrphanObjActiveCases))]
        public void ObjActive_NonOrphan_CorrectlyTracksActualObjectActiveState(
            bool aStartsActive, float pDefault, float expectedObjActiveA, bool expectedAActive)
        {
            var objA = CreateChild(_root, "A");
            objA.SetActive(aStartsActive);
            var objB = CreateChild(_root, "B");
            objB.SetActive(false);
    
            var graph = new ReactionGraph();
            graph.Parameters.EnsureParameter("P", pDefault);
    
            // Three nodes drive A → driverCount=3 → ForwardObjectActiveDriversTransform skips
            // forwarding (it only forwards when driverCount ≤ 2), so ObjectActiveState(A) in
            // the second rule is preserved and becomes InternalParameterCondition("ObjActive/A").
            graph.AddNode(new ReactionNode(
                new ParameterExpression("P", 0.5f, ParameterExpression.ConditionMode.GreaterThan),
                new DriveActiveState(objA, true)
            ));
            graph.AddNode(new ReactionNode(new Constant(false), new DriveActiveState(objA, false)));
            graph.AddNode(new ReactionNode(new Constant(false), new DriveActiveState(objA, false)));
    
            // Second group reads A's active state — keeps ObjActive/A alive after pruning.
            graph.AddNode(new ReactionNode(
                new ObjectActiveState(objA, ObjectActiveState.State.Active),
                new DriveActiveState(objB, true)
            ));
    
            Build(graph);
    
            var objActiveAName = _vac.Parameters.Keys.Single(k => k.Contains("ObjActive/A"));
            Assert.AreEqual(expectedObjActiveA, graph.Parameters.GetParameterInitialValue(objActiveAName),
                "ObjActive/A must reflect A's actual active state (not just whether the RC rule fired)");
            Assert.AreEqual(expectedAActive, objA.activeSelf,
                "A's scene state must match the RC-evaluated initial state");
        }
    
        // ── PruneOrphanedInternalParameters preserves condition-only RC params ─
        //
        // Unity backend preprocessing creates $$MA/RC/ActiveSelf$N parameters and
        // embeds them in ParameterExpression conditions. These have no effect-target nodes, so
        // pruning them would leave generated effect-layer transitions referencing a missing VAC
        // parameter, which Unity silently treats as 0.
    
        [Test]
        public void EnsureParameterPresent_ConvertsBoolParameterAndRetainsDefault()
        {
            _vac.Parameters = _vac.Parameters.Add("BoolParameter", new AnimatorControllerParameter
            {
                name = "BoolParameter",
                type = AnimatorControllerParameterType.Bool,
                defaultBool = true
            });
    
            var graph = new ReactionGraph();
            graph.AddNode(new ReactionNode(new ParameterExpression("BoolParameter"), new NullAction()));
            Build(graph);
    
            var parameter = _vac.Parameters["BoolParameter"];
            Assert.AreEqual(AnimatorControllerParameterType.Float, parameter.type);
            Assert.AreEqual(1.0f, parameter.defaultFloat);
            Assert.AreEqual(1.0f, graph.Parameters.GetParameterInitialValue("BoolParameter"));
        }
    
        [Test]
        public void EnsureParameterPresent_ConvertsIntParameterAndRetainsDefault()
        {
            _vac.Parameters = _vac.Parameters.Add("IntParameter", new AnimatorControllerParameter
            {
                name = "IntParameter",
                type = AnimatorControllerParameterType.Int,
                defaultInt = 42
            });
    
            var graph = new ReactionGraph();
            graph.AddNode(new ReactionNode(new ParameterExpression("IntParameter"), new NullAction()));
            Build(graph);
    
            var parameter = _vac.Parameters["IntParameter"];
            Assert.AreEqual(AnimatorControllerParameterType.Float, parameter.type);
            Assert.AreEqual(42.0f, parameter.defaultFloat);
            Assert.AreEqual(42.0f, graph.Parameters.GetParameterInitialValue("IntParameter"));
        }
    
        [Test]
        public void PruneOrphanedInternalParameters_PreservesRcParamReferencedInCondition()
        {
            var objA = CreateChild(_root, "A");
            objA.SetActive(false);
    
            // Simulate Unity backend preprocessing: create an RC-prefixed
            // parameter and use it in a ParameterExpression condition of an external-effect node.
            var graph = new ReactionGraph();
            var activeSelfParam = graph.Parameters.AddParameter("ActiveSelf", 1.0f);
            graph.AddNode(new ReactionNode(
                new ParameterExpression(activeSelfParam, 0.5f, ParameterExpression.ConditionMode.GreaterThan),
                new DriveActiveState(objA, true)
            ));
    
            Build(graph);
    
            Assert.IsTrue(_vac.Parameters.ContainsKey(activeSelfParam),
                $"RC parameter '{activeSelfParam}' is referenced in a ParameterExpression condition " +
                "of a surviving node and must not be pruned from the VAC");
            Assert.AreEqual(1.0f, graph.Parameters.GetParameterInitialValue(activeSelfParam),
                "The preserved parameter must retain its initial value for correct blend-tree behavior");
        }
    
        [Test]
        public void Build_InactiveDriveParameterPreservesExistingDefault()
        {
            _vac.Parameters = _vac.Parameters.Add("IntParameter", new AnimatorControllerParameter
            {
                name = "IntParameter",
                type = AnimatorControllerParameterType.Int,
                defaultInt = 42,
            });
    
            var graph = new ReactionGraph();
            graph.AddNode(new ReactionNode(new Constant(false), new DriveParameter("IntParameter", 1f)));
            Build(graph);
    
            var parameter = _vac.Parameters["IntParameter"];
            Assert.AreEqual(AnimatorControllerParameterType.Float, parameter.type);
            Assert.AreEqual(42f, parameter.defaultFloat);
        }
    
    }
}
