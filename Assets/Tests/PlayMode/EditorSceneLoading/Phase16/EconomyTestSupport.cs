#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using AnimalCafe.BusinessDay;
using AnimalCafe.CafeLoop;
using AnimalCafe.Core.Time;
using AnimalCafe.Customers;
using AnimalCafe.Decoration;
using AnimalCafe.Economy;
using AnimalCafe.Employees;
using AnimalCafe.Layout;
using AnimalCafe.Navigation;
using AnimalCafe.Tests.PlayMode.EditorSceneLoading;
using AnimalCafe.Tests.PlayMode.Phase14;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AnimalCafe.Tests.PlayMode.Phase16
{
    public abstract class EconomyTestSupport
    {
        private const string Machine = "12000000000000000000000000000005";
        private Scene scene;
        private float capture, scale;
        private UnityEngine.InputSystem.InputActionAsset[] inputs;

        protected CafeLoopController loop;
        protected CustomerFlowController customers;
        protected EmployeeFlowController employees;
        protected PickupCupDisplay cups;
        protected DecorationModeController decoration;
        protected NavigationWorld world;
        protected NavigationLayoutAdapter adapter;
        protected GameTimeService time;
        protected EconomyService economy;
        protected BusinessDayController day;
        protected FakeClock clock;
        protected const double OpenSeconds = 10;
        protected const double RestSeconds = 5;

        protected sealed class FakeClock
        {
            public double Now;
            public double Read() => Now;
        }

        [UnitySetUp]
        public IEnumerator LoadRuntime()
        {
            capture = Time.captureDeltaTime;
            scale = Time.timeScale;
            Time.captureDeltaTime = 1f / 60;
            // Use the same real layout and connected runtime as the P14 decoration fixtures.
            scene = EditorSceneManager.LoadSceneInPlayMode("Assets/Scenes/Validation/Phase12CustomerQueue.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            inputs = Phase8SceneInputTestCleanup.CaptureAssets(scene);
            customers = Find<CustomerFlowController>();
            customers.AutoSpawn = false;
            world = Find<NavigationWorld>();
            adapter = Find<NavigationLayoutAdapter>();
            time = Find<GameTimeService>();
            decoration = Find<DecorationModeController>();
            var layout = Find<CafeLayoutRuntime>();
            yield return Until(() => !string.IsNullOrEmpty(customers.SelectedRegisterId), "existing register binding", 120);

            var host = new GameObject("P16 economy fixture");
            SceneManager.MoveGameObjectToScene(host, scene);
            cups = host.AddComponent<PickupCupDisplay>();
            employees = host.AddComponent<EmployeeFlowController>();
            var staff = new SerializedObject(employees);
            var ceramicCup = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Phase4/Prefabs/PF_Item_CeramicCup_01.prefab");
            staff.FindProperty("cupPrefab").objectReferenceValue = ceramicCup;
            staff.ApplyModifiedPropertiesWithoutUndo();
            var grid = (Transform)new SerializedObject(decoration).FindProperty("gridRoot").objectReferenceValue;
            employees.Configure(world, adapter, layout, decoration, time, customers, grid, Prefab("Shiba"), Prefab("Westie"), cups);
            ConfigureCustomerCarry(ceramicCup);

            ConfigureRuntimeCafe(host, 10);
            Assert.That(Find<CafeLoopController>(), Is.SameAs(loop));
            Assert.That(time.TrySetSpeed(GameSpeed.Normal), Is.True, time.ResumeBlockReason);
            yield return UntilReady();
            Assert.That(customers.Snapshot, Is.Empty);
        }

        protected void ConfigureRuntimeCafe(GameObject host, long coffeePrice)
        {
            loop = host.AddComponent<CafeLoopController>();
            var owner = new SerializedObject(loop);
            owner.FindProperty("enableEconomy").boolValue = true;
            owner.FindProperty("coffeePrice").longValue = coffeePrice;
            owner.ApplyModifiedPropertiesWithoutUndo();
            loop.Configure(customers, employees, cups, time, adapter, decoration);
            economy = loop.Economy;
            Assert.That(economy, Is.Not.Null);
            clock = new FakeClock();
            day = host.AddComponent<BusinessDayController>();
            day.Initialize(loop, new BusinessDaySettings(OpenSeconds, RestSeconds), clock.Read, true);
            loop.HoldCollection = true;
        }

        [UnityTearDown]
        public IEnumerator UnloadRuntime()
        {
            if (loop != null) UnityEngine.Object.Destroy(loop.gameObject);
            yield return null;
            if (scene.IsValid() && scene.isLoaded)
            {
                SceneManager.SetActiveScene(SceneManager.CreateScene("P16 economy cleanup"));
                yield return SceneManager.UnloadSceneAsync(scene);
            }
            Phase8SceneInputTestCleanup.DisposeReleasedAssets(inputs ?? Array.Empty<UnityEngine.InputSystem.InputActionAsset>());
            Time.captureDeltaTime = capture;
            Time.timeScale = scale;
        }

        protected IEnumerator Spawn()
        {
            yield return CafeLoopRuntimeProof.PreparePositiveAdmission(loop, customers, world, 4000);
            Assert.That(customers.TrySpawn(), Is.True, customers.Status);
        }

        protected IEnumerator UntilReady() => Until(
            () => loop.CanProgress && employees.Snapshot.Count == 2 && employees.Snapshot.All(e => e.State == EmployeeState.Idle),
            "running Cafe with both employees at their stations");

        protected IEnumerator Until(Func<bool> condition, string milestone, int maxFrames = 4000)
        {
            for (var frame = 0; frame < maxFrames && !condition(); frame++) yield return null;
            if (condition()) yield break;
            var taskState = employees == null ? "" : string.Join(" / ", employees.Snapshot.Select(e => e.Role + " " + e.State + " " + e.Failure));
            var loopSnapshot = loop != null ? loop.Snapshot : null;
            Assert.Fail(milestone + " | " + customers.Status + " | " + loopSnapshot?.Status + " " + loopSnapshot?.Failure + " | " + taskState);
        }

        protected void RotateMachinePreview()
        {
            Assert.That(decoration.TryBeginExistingFunctionalSurfacePreview(FunctionalSurfacePreviewKind.MountedEquipment, Machine), Is.True);
            Assert.That(decoration.TryRotateFunctionalSurfacePreview(), Is.True);
        }

        protected void ConfirmChangedLayout()
        {
            var version = decoration.CompletedLayoutChangeVersion;
            decoration.EnterDecorationMode();
            RotateMachinePreview();
            Assert.That(decoration.TryConfirmFunctionalSurfacePreview(), Is.True);
            decoration.ExitDecorationMode();
            Assert.That(decoration.CompletedLayoutChangeVersion, Is.EqualTo(version + 1));
        }

        protected void AssertEconomy(long balance, long sold, long revenue)
        {
            var snapshot = economy.Snapshot;
            Assert.That(snapshot.Balance, Is.EqualTo(balance), "Balance");
            Assert.That(snapshot.SoldCount, Is.EqualTo(sold), "Sold count");
            Assert.That(snapshot.NetRevenue, Is.EqualTo(revenue), "Net revenue");
        }

        private T Find<T>() where T : Component => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<T>(true)).Single();

        private void ConfigureCustomerCarry(GameObject ceramicCup)
        {
            // Phase 12 predates Carry. Apply the existing P14 prefabs and appearances to this Scene instance.
            var data = new SerializedObject(customers);
            var prefabs = data.FindProperty("prefabs");
            var appearances = new CustomerCarryPresenter.Appearance[prefabs.arraySize];
            for (var i = 0; i < appearances.Length; i++)
            {
                var reference = prefabs.GetArrayElementAtIndex(i);
                var species = ((NavigationActor)reference.objectReferenceValue).ActorId;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/Phase14/Customers/PF_{species}_P14Customer.prefab")
                    .GetComponent<NavigationActor>();
                var employee = Prefab(species);
                var visual = new SerializedObject(employee.GetComponent<EmployeeVisualPresenter>());
                appearances[i] = new CustomerCarryPresenter.Appearance
                {
                    CustomerPrefab = prefab,
                    CarryController = employee.ModelAnimator.runtimeAnimatorController,
                    CupLocalPosition = visual.FindProperty("cupLocalPosition").vector3Value,
                    CupLocalRotation = visual.FindProperty("cupLocalRotation").quaternionValue,
                    CupLocalScale = visual.FindProperty("cupLocalScale").vector3Value
                };
                reference.objectReferenceValue = prefab;
            }
            data.ApplyModifiedPropertiesWithoutUndo();
            customers.ConfigureCollectedCarry(ceramicCup, appearances);
        }

        private static NavigationActor Prefab(string species) => AssetDatabase.LoadAssetAtPath<GameObject>(
            $"Assets/Art/Phase13/Employees/{species}/PF_{species}_Employee.prefab").GetComponent<NavigationActor>();
    }
}
#endif
