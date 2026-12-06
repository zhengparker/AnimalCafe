using System;
using System.Collections.Generic;
using System.Linq;
using AnimalCafe.Camera;
using AnimalCafe.Content;
using AnimalCafe.Core.Time;
using AnimalCafe.Decoration.Input;
using AnimalCafe.Interaction;
using AnimalCafe.Layout;
using AnimalCafe.UI;
using AnimalCafe.UI.Decoration;
using AnimalCafe.UI.Feedback;
using AnimalCafe.UI.Foundation;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AnimalCafe.Decoration
{
    /// <summary>
    /// Coordinates the one-scene Decoration Mode transaction and its mobile input.
    /// </summary>
    public sealed class DecorationModeController : MonoBehaviour,
        IDecorationTouchHitClassifier
    {
        private const string ClosedHudLabel = "Decoration";
        private const string OpenHudLabel = "Done";
        [SerializeField] private AnimalCafe.UI.P8R.P8RAppearance p8rAppearance;

        [Header("Runtime data")]
        [SerializeField] private CafeLayoutRuntime layoutRuntime;
        [SerializeField] private AnimalCafe.Navigation.NavigationDecorationBridge navigationBridge;
        [SerializeField] private FurnitureContentCatalog contentCatalog;
        [SerializeField] private DecorationCatalogueAsset catalogueAsset;
        [SerializeField] private DecorationCatalogueAsset phase8FurnitureCatalogueAsset;
        [SerializeField] private SurfaceStyleCatalogueAsset floorStyleCatalogue;
        [SerializeField] private SurfaceStyleCatalogueAsset wallpaperStyleCatalogue;
        [SerializeField] private SurfaceStyleCatalogueAsset paintStyleCatalogue;
        [SerializeField] private SurfaceStyleCatalogueAsset wainscotingStyleCatalogue;
        [SerializeField] private WallMountedCatalogueAsset wallDecorCatalogue;
        [SerializeField] private WallMountedCatalogueAsset windowCatalogue;
        [SerializeField] private WallSurfaceAuthoring[] phase7WallAuthoring =
            Array.Empty<WallSurfaceAuthoring>();
        [SerializeField] private WallMountedSeedAuthoring[] phase7MountedSeeds =
            Array.Empty<WallMountedSeedAuthoring>();

        [Header("Camera and world")]
        [SerializeField] private UnityEngine.Camera targetCamera;
        [SerializeField] private CameraSettings cameraSettings;
        [SerializeField] private CafeCameraController cameraController;
        [SerializeField] private SceneInteractionController sceneInteraction;
        [SerializeField] private Collider floorCollider;
        [SerializeField] private Transform gridRoot;
        [SerializeField] private Transform furnitureRepresentationRoot;
        [SerializeField] private Transform furniturePreviewRoot;
        [SerializeField] private Transform gridVisualRoot;
        [SerializeField] private Material gridMaterialTemplate;
        [SerializeField] private AnimalCafeUiTheme uiTheme;
        [SerializeField] private FurnitureSceneRegistry sceneRegistry;
        [SerializeField] private FurniturePreviewView previewView;
        [SerializeField] private GridHighlightView gridView;
        [SerializeField] private DecorationCameraDriver cameraDriver;

        [Header("Functional Surface Views")]
        [SerializeField] private SurfaceMountedSceneRegistry surfaceMountedSceneRegistry;
        [SerializeField] private SurfaceMountedPreviewView surfaceMountedPreviewView;
        [SerializeField] private PickUpPointIndicatorView pickUpPointIndicatorView;
        [SerializeField] private ValidationMessageView validationMessageView;
        [SerializeField] private Transform surfaceMountedRepresentationRoot;
        [SerializeField] private Transform functionalSurfacePreviewRoot;
        [SerializeField] private Transform pickUpPointIndicatorRoot;
        [SerializeField] private GameObject functionalSurfacePreviewPrefab;
        [SerializeField] private GameObject pickUpPointIndicatorPrefab;
        [SerializeField] private InteractionAnchorDebugView interactionAnchorDebugView;
        [SerializeField] private Transform interactionAnchorDebugRoot;
        [SerializeField] private Material employeeAnchorDebugMaterial;
        [SerializeField] private Material customerAnchorDebugMaterial;
        [SerializeField] private bool interactionAnchorDebugVisible;

        [Header("Decoration UI")]
        [SerializeField] private DecorationCatalogueView catalogueView;
        [SerializeField] private DecorationActionBarView actionBarView;
        [SerializeField] private DecorationStoreModalView storeModalView;
        [SerializeField] private DecorationModeTabsView modeTabsView;
        [SerializeField] private DecorationFloorRangeView floorRangeView;
        [SerializeField] private DecorationExitModalView exitModalView;
        [SerializeField] private Button decorationModeButton;
        [SerializeField] private TMP_Text decorationModeButtonLabel;
        [SerializeField] private TimeControlPanel timeControlPanel;

        [Header("Shared services")]
        [SerializeField] private MonoBehaviour gameTimeServiceBehaviour;
        [SerializeField] private MonoBehaviour touchSourceBehaviour;
        [SerializeField] private MouseDecorationInputSource mouseSourceBehaviour;

        [Header("Provisional mobile feel")]
        [SerializeField, Min(0f)] private float furnitureDragOffsetPixels;
        [SerializeField, Min(0f)] private float furnitureHoverHeight = 0.35f;

        // Tests inject pure interfaces here; production uses the serialized behaviours above.
        private IGameTimeService gameTimeServiceOverride;
        private IDecorationTouchSource touchSourceOverride;
        private IMouseDecorationInputSource mouseSourceOverride;
        private DecorationGridSpace gridSpace;

        private readonly UiView modeView = new UiView(
            "decoration.mode",
            UiViewKind.MainPanel,
            UiPausePolicy.PauseGame,
            UiOutsideDismissPolicy.NotDismissible);
        private readonly List<RaycastResult> uiRaycastResults = new List<RaycastResult>();
        private readonly Dictionary<string, float> formalHitDistances =
            new Dictionary<string, float>(StringComparer.Ordinal);
        private readonly Vector3[] actionPresentationCorners = new Vector3[4];
        private readonly Vector3[] previewHitCorners = new Vector3[8];

        private DecorationSession session;
        private SurfaceDecorationSession surfaceSession;
        private WallMountedDecorationSession wallMountedSession;
        private FunctionalSurfaceDecorationSession functionalSurfaceSession;
        private readonly Dictionary<string, SurfaceStyleDefinitionAsset> phase7StylesById =
            new Dictionary<string, SurfaceStyleDefinitionAsset>(StringComparer.Ordinal);
        private readonly Dictionary<string, WallMountedDefinitionAsset> phase7WallDefinitionsById =
            new Dictionary<string, WallMountedDefinitionAsset>(StringComparer.Ordinal);
        private WallMountedLayout phase7WallMountedLayout;
        private RoomSurfaceLayout phase7RoomSurfaceLayout;
        private string selectedWallTarget;
        private string wallMountedDisplaySurfaceId;
        private WallSlotPosition wallMountedDisplayPosition;
        [SerializeField] private WallMountedPreviewView wallMountedProjectionView;
        [SerializeField] private WallMountedSceneRegistry wallMountedSceneRegistry;
        [SerializeField] private WallSurfaceRegistry wallSurfaceRegistry;
        [SerializeField] private FloorSurfaceGridView floorSurfaceGridView;
        [SerializeField] private Material projectionValidMaterial;
        [SerializeField] private Material projectionInvalidMaterial;
        [SerializeField] private WallOcclusionFadeView wallOcclusionFadeView;
        private UiPauseCoordinator pauseCoordinator;
        private UiPointerBoundary pointerBoundary;
        private UiNavigationCoordinator navigationCoordinator;
        private UiTransitionRunner transitionRunner;
        private DecorationTouchRouter touchRouter;
        private IDecorationTouchSource touchSource;
        private IMouseDecorationInputSource mouseSource;
        private PointerDeviceFamily activePointerDeviceFamily;
        private IUiPauseHandle pauseHandle;
        private IDisposable sceneInputSuppressionHandle;
        private UiViewHandle modeViewHandle;
        private string hiddenSourceInstanceId;
        private string hiddenWallMountedSourceInstanceId;
        private string hiddenFunctionalSurfaceSourceInstanceId;
        private GridPosition? mountedPreviewFloorPosition;
        private string previewDefinitionId;
        private bool furnitureDragScreenPositionInitialized;
        private Vector2 lastFurnitureDragScreenPosition;
        private bool isOpen;
        private bool isEntering;
        private bool isCleaningUp;
        private bool cleanupRequired;
        private bool cameraEnabledBeforeEnter;
        private bool cameraStateCaptured;
        private bool viewEventsSubscribed;
        private bool hudListenerInstalled;
        private bool runtimeBootstrapComplete;
        private bool viewsConfigured;
        private bool catalogueBound;
        private bool phase7CatalogueBound;
        private bool hasPublishedReadinessFeedback;
        private bool functionalSurfaceStoreConfirmationPending;
        private bool hasConfirmedLayoutChanges;
        private IReadOnlyList<DecorationCategoryModel> phase7CatalogueCategories;
        private RectTransform nonSurfaceActionHost;
        private CashRegisterSideIndicatorView cashRegisterSideIndicators;
        private DecorationModeKind activeMode = DecorationModeKind.Furniture;
        private SurfaceEditScope floorRange = SurfaceEditScope.WholeRoomFloor;
        private GridPosition? selectedFloorTarget;
        private float sanitizedFurnitureDragOffsetPixels;
        private float sanitizedFurnitureHoverHeight;
        private EventSystem uiPointerEventSystem;
        private PointerEventData uiPointerEventData;
        private ValidationMessageView subscribedReadinessView;
        private DecorationCatalogueView subscribedCataloguePresentation;

        public bool IsOpen => isOpen;
        // Only normal Done after committed edits advances this marker; shutdown keeps NPCs.
        // 仅正常完成已确认修改递增；顾客与员工各自决定如何响应。
        public long CompletedLayoutChangeVersion { get; private set; }
        public event Action<long> ChangedLayoutExitPreparing;
        public bool HasPendingSpeedRestore => pauseCoordinator != null && pauseCoordinator.HasPendingRestore;
        public bool TryRestorePendingSpeed() => !isOpen && !isCleaningUp &&
            pauseCoordinator != null && pauseCoordinator.TryRestorePendingSpeed();
        public DecorationModeKind ActiveMode => activeMode;
        public SurfaceEditScope FloorRange => floorRange;
        public GridPosition? SelectedFloorTarget => selectedFloorTarget;
        public SurfacePreviewTransaction ActiveSurfacePreview => surfaceSession?.ActivePreview;
        public WallMountedPlacementPreview ActiveWallMountedPreview => wallMountedSession?.ActivePreview;
        public FunctionalSurfacePlacementPreview ActiveFunctionalSurfacePreview =>
            functionalSurfaceSession?.ActivePreview;
        public event Action ExitDiscardConfirmationRequested;

        public void ConfigurePhase8Scene(
            SurfaceMountedSceneRegistry mountedRegistry,
            SurfaceMountedPreviewView mountedPreview,
            PickUpPointIndicatorView pickUpIndicators,
            ValidationMessageView validationView = null)
        {
            surfaceMountedSceneRegistry = mountedRegistry;
            surfaceMountedPreviewView = mountedPreview;
            pickUpPointIndicatorView = pickUpIndicators;
            validationMessageView = validationView;
            RebindReadinessPresentation(isActiveAndEnabled ? validationMessageView : null);
            HandleP8RReadinessPresentationChanged();
            RebuildConfirmedFunctionalSurfaceViews();
        }

        public void ConfigurePhase7Runtime(
            RoomSurfaceLayout roomSurfaceLayout,
            IEnumerable<SurfaceStyleDefinitionAsset> surfaceStyles,
            WallMountedLayout wallMountedLayout,
            IEnumerable<WallMountedDefinitionAsset> wallMountedDefinitions)
        {
            var styles = surfaceStyles?.ToArray()
                ?? throw new ArgumentNullException(nameof(surfaceStyles));
            var definitions = wallMountedDefinitions?.ToArray()
                ?? throw new ArgumentNullException(nameof(wallMountedDefinitions));
            surfaceSession = new SurfaceDecorationSession(
                roomSurfaceLayout ?? throw new ArgumentNullException(nameof(roomSurfaceLayout)),
                styles);
            wallMountedSession = new WallMountedDecorationSession(
                wallMountedLayout ?? throw new ArgumentNullException(nameof(wallMountedLayout)),
                definitions);
            phase7WallMountedLayout = wallMountedLayout;
            phase7RoomSurfaceLayout = roomSurfaceLayout;
            phase7StylesById.Clear();
            foreach (var style in styles) phase7StylesById.Add(style.StyleId, style);
            phase7WallDefinitionsById.Clear();
            foreach (var definition in definitions)
                phase7WallDefinitionsById.Add(definition.DefinitionId, definition);
        }

        public bool TryBeginFunctionalSurfacePreview(
            DecorationCatalogueItemKind kind,
            string definitionId,
            SurfaceSlotAddress address)
        {
            if (functionalSurfaceSession == null || HasAnyActivePreview())
            {
                ExplainEditingRestriction();
                return false;
            }

            mountedPreviewFloorPosition = null;
            FunctionalSurfacePlacementResult result;
            switch (kind)
            {
                case DecorationCatalogueItemKind.CashRegister:
                case DecorationCatalogueItemKind.CoffeeMachine:
                    result = functionalSurfaceSession.BeginCreateMounted(definitionId, address);
                    break;
                case DecorationCatalogueItemKind.PickUpPoint:
                    result = functionalSurfaceSession.BeginCreatePickUp(address);
                    break;
                default:
                    return false;
            }

            if (functionalSurfaceSession.ActivePreview == null)
            {
                return false;
            }

            ShowFunctionalSurfacePreviewChrome();
            RefreshFunctionalSurfacePreviewViews();
            return true;
        }

        public bool TryBeginExistingFunctionalSurfacePreview(
            FunctionalSurfacePreviewKind kind,
            string instanceId)
        {
            if (functionalSurfaceSession == null || HasAnyActivePreview())
            {
                return false;
            }

            mountedPreviewFloorPosition = null;
            var result = kind == FunctionalSurfacePreviewKind.MountedEquipment
                ? functionalSurfaceSession.BeginMoveMounted(instanceId)
                : kind == FunctionalSurfacePreviewKind.PickUpPoint
                    ? functionalSurfaceSession.BeginMovePickUp(instanceId)
                    : FunctionalSurfacePlacementResult.Failure(
                        FunctionalSurfacePlacementFailureReason.UnsupportedAction);
            if (functionalSurfaceSession.ActivePreview != null)
            {
                ShowFunctionalSurfacePreviewChrome();
            }
            RefreshFunctionalSurfacePreviewViews();
            // A blocked placement can still begin a preview so the player can repair it.
            // 开始编辑成功不等于当前位置已经可以 Confirm。
            return functionalSurfaceSession.ActivePreview != null;
        }

        public bool TryMoveFunctionalSurfacePreview(SurfaceSlotAddress address)
        {
            if (functionalSurfaceSession?.ActivePreview == null)
            {
                return false;
            }

            var result = functionalSurfaceSession.MovePreview(address);
            if (FunctionalSurfaceViewPositioning.TryResolveSlot(
                address, sceneRegistry, out _, out _))
            {
                mountedPreviewFloorPosition = null;
            }
            RefreshFunctionalSurfacePreviewViews();
            return result.Succeeded;
        }

        public bool TryRotateFunctionalSurfacePreview()
        {
            if (functionalSurfaceSession?.ActivePreview == null)
            {
                return false;
            }

            var result = functionalSurfaceSession.RotatePreview();
            RefreshFunctionalSurfacePreviewViews();
            return result.Succeeded;
        }

        public bool TryConfirmFunctionalSurfacePreview()
        {
            if (functionalSurfaceSession?.ActivePreview == null)
            {
                return false;
            }

            if (navigationBridge != null && !navigationBridge.CanConfirmMounted(functionalSurfaceSession.ActivePreview, out var navigationReason))
            { ShowNavigationRejection(navigationReason); return false; }
            var result = functionalSurfaceSession.Confirm();
            if (result.Succeeded)
            {
                PublishConfirmedLayoutMutation();
            }
            else
            {
                RefreshFunctionalSurfacePreviewViews();
            }
            return result.Succeeded;
        }

        public bool TryStoreFunctionalSurfacePreview()
        {
            if (functionalSurfaceSession?.ActivePreview == null)
            {
                return false;
            }

            var result = functionalSurfaceSession.ConfirmStore();
            if (result.Succeeded)
            {
                PublishConfirmedLayoutMutation();
            }
            else
            {
                RefreshFunctionalSurfacePreviewViews();
            }
            return result.Succeeded;
        }

        public void CancelFunctionalSurfacePreview()
        {
            functionalSurfaceStoreConfirmationPending = false;
            functionalSurfaceSession?.Cancel();
            RebuildConfirmedFunctionalSurfaceViews();
        }

        public bool InitializePhase7RuntimeIfConfigured()
        {
            if (surfaceSession != null && wallMountedSession != null)
            {
                return true;
            }

            if (layoutRuntime == null
                || phase7WallAuthoring == null
                || phase7WallAuthoring.Length != 2
                || phase7WallAuthoring.Any(item => item == null)
                || floorStyleCatalogue == null
                || wallpaperStyleCatalogue == null
                || paintStyleCatalogue == null
                || wainscotingStyleCatalogue == null
                || wallDecorCatalogue == null
                || windowCatalogue == null)
            {
                return false;
            }

            var initialFloor = floorStyleCatalogue.Entries.FirstOrDefault(item => item != null);
            var initialWall = paintStyleCatalogue.Entries.FirstOrDefault(item =>
                item != null && !item.IsNoneOption);
            if (initialFloor == null || initialWall == null)
            {
                return false;
            }

            layoutRuntime.InitializePhase7Layouts(
                "room.main",
                phase7WallAuthoring,
                initialWall.StyleId,
                initialFloor.StyleId);
            var styles = floorStyleCatalogue.Entries
                .Concat(wallpaperStyleCatalogue.Entries)
                .Concat(paintStyleCatalogue.Entries)
                .Concat(wainscotingStyleCatalogue.Entries);
            var definitions = wallDecorCatalogue.Entries.Concat(windowCatalogue.Entries);
            ConfigurePhase7Runtime(
                layoutRuntime.RoomSurfaceLayout,
                styles,
                layoutRuntime.WallMountedLayout,
                definitions);
            SeedAuthoredWallMountedItems();
            return true;
        }

        public void ConfigurePhase7Ui(
            DecorationModeTabsView tabs,
            DecorationFloorRangeView rangeView,
            DecorationExitModalView exitModal)
        {
            UnsubscribePhase7Ui();
            modeTabsView = tabs;
            floorRangeView = rangeView;
            exitModalView = exitModal;
            pointerBoundary ??= new UiPointerBoundary();
            if (exitModalView != null)
            {
                exitModalView.Configure(pointerBoundary);
                exitModalView.gameObject.SetActive(false);
            }
            SubscribePhase7Ui();
            SetPhase7ChromeVisible(isOpen);
            modeTabsView?.SetActive(activeMode);
            floorRangeView?.SetSelected(floorRange);
        }

        public void ConfigurePhase7Scene(
            IEnumerable<WallSurfaceAuthoring> wallAuthoring,
            WallMountedPreviewView projectionView,
            WallSurfaceRegistry surfaceRegistry = null,
            FloorSurfaceGridView floorGridView = null,
            WallMountedSceneRegistry mountedSceneRegistry = null)
        {
            phase7WallAuthoring = wallAuthoring?.ToArray()
                ?? throw new ArgumentNullException(nameof(wallAuthoring));
            if (phase7WallAuthoring.Any(item => item == null))
            {
                throw new ArgumentException(
                    "Wall authoring cannot contain null entries.",
                    nameof(wallAuthoring));
            }
            wallMountedProjectionView = projectionView
                ?? throw new ArgumentNullException(nameof(projectionView));
            wallSurfaceRegistry = surfaceRegistry;
            floorSurfaceGridView = floorGridView;
            wallMountedSceneRegistry = mountedSceneRegistry ?? wallMountedSceneRegistry;
            if (phase7RoomSurfaceLayout != null)
            {
                wallSurfaceRegistry?.RenderConfirmed(phase7RoomSurfaceLayout);
                floorSurfaceGridView?.RenderConfirmed(phase7RoomSurfaceLayout);
            }
        }

        public void ConfigurePhase7Catalogue(
            DecorationCatalogueView view,
            IReadOnlyList<DecorationCategoryModel> categories)
        {
            catalogueView = view ?? throw new ArgumentNullException(nameof(view));
            phase7CatalogueCategories = categories
                ?? throw new ArgumentNullException(nameof(categories));
            RebindCataloguePresentation(isActiveAndEnabled ? catalogueView : null);
            BindCatalogueForActiveMode();
            phase7CatalogueBound = true;
            catalogueBound = true;
        }

        public bool TryHandleSceneTap(DecorationTouchHit hit)
        {
            if (!AcceptsSceneHit(activeMode, hit.Kind))
            {
                return false;
            }

            switch (activeMode)
            {
                case DecorationModeKind.Floor:
                    if (!hit.FloorPosition.HasValue || surfaceSession == null)
                    {
                        return false;
                    }
                    if (surfaceSession.ActivePreview == null)
                    {
                        if (floorRange != SurfaceEditScope.SingleGridFloor)
                        {
                            return false;
                        }
                        var began = surfaceSession.BeginSingleGridFloor(hit.FloorPosition.Value);
                        if (!began.Succeeded)
                        {
                            return false;
                        }
                    }
                    else if (surfaceSession.ActivePreview.Scope != SurfaceEditScope.SingleGridFloor)
                    {
                        return false;
                    }
                    selectedFloorTarget = hit.FloorPosition.Value;
                    var floorSelected = surfaceSession.SelectFloorGrid(hit.FloorPosition.Value).Succeeded;
                    if (floorSelected)
                    {
                        RefreshSurfacePreviewViews();
                        ShowPhase7ActionForActivePreview();
                    }
                    return floorSelected;

                case DecorationModeKind.Wall:
                    if (surfaceSession == null || string.IsNullOrEmpty(hit.SurfaceId))
                    {
                        return false;
                    }

                    var beginWall = surfaceSession.BeginWall(hit.SurfaceId);
                    if (!beginWall.Succeeded)
                    {
                        return false;
                    }

                    selectedWallTarget = hit.SurfaceId;
                    wallSurfaceRegistry?.SetSelectedSurface(hit.SurfaceId);
                    RefreshSurfaceCatalogueState();
                    UpdateWallOcclusionFade(hit.SurfaceId);
                    ShowPhase7ActionForActivePreview();
                    return true;

                case DecorationModeKind.WallDecor:
                    if (hit.Kind != DecorationTouchHitKind.WallMounted
                        || string.IsNullOrEmpty(hit.TargetId)
                        || wallMountedSession?.ActivePreview != null)
                    {
                        return false;
                    }
                    var existing = wallMountedSession.BeginExisting(hit.TargetId);
                    if (existing.Succeeded)
                    {
                        HideWallMountedSource(hit.TargetId);
                        UpdateWallMountedProjection();
                        ShowPhase7ActionForActivePreview();
                    }
                    return existing.Succeeded;

                default:
                    return false;
            }
        }

        public bool TryBeginWallPreview(
            string surfaceId,
            SurfaceStyleKind layer,
            string styleId)
        {
            if (activeMode != DecorationModeKind.Wall
                || surfaceSession == null)
            {
                return false;
            }

            if (surfaceSession.ActivePreview == null)
            {
                var begin = surfaceSession.BeginWall(surfaceId);
                if (!begin.Succeeded)
                {
                    return false;
                }
            }
            else if (!string.Equals(
                         surfaceSession.ActivePreview.TargetWallSurfaceId,
                         surfaceId,
                         StringComparison.Ordinal))
            {
                return false;
            }

            var select = surfaceSession.SelectStyle(styleId);
            if (select.Succeeded)
            {
                RefreshSurfacePreviewViews();
                ShowPhase7ActionForActivePreview();
                return true;
            }

            return false;
        }

        public bool TrySelectCatalogueItem(DecorationCatalogueItemModel item)
        {
            if (item == null)
            {
                return false;
            }

            // Surface swatches edit the current transaction; only a NEW object is blocked.
            // 地板/墙面换样式属于同一 Preview，不拦截这些操作。
            if (HasAnyActivePreview() && item.Kind != DecorationCatalogueItemKind.Floor
                && item.Kind != DecorationCatalogueItemKind.WallSurface)
            {
                ExplainEditingRestriction();
                return false;
            }

            if (activeMode == DecorationModeKind.Furniture
                && (item.Kind == DecorationCatalogueItemKind.CashRegister
                    || item.Kind == DecorationCatalogueItemKind.CoffeeMachine)
                && item.FurnitureDefinition != null
                && TryFindPreferredFunctionalSurfaceAddress(
                    item.Kind,
                    item.ItemId,
                    out var mountedAddress))
            {
                return TryBeginFunctionalSurfacePreview(
                    item.Kind,
                    item.ItemId,
                    mountedAddress);
            }

            if (activeMode == DecorationModeKind.Furniture
                && item.Kind == DecorationCatalogueItemKind.Furniture
                && item.FurnitureDefinition != null)
            {
                var before = session?.State;
                HandleCatalogueSelected(item.FurnitureDefinition);
                return session != null
                    && session.State == DecorationSessionState.PreviewingNewFurniture
                    && session.State != before;
            }

            if (activeMode == DecorationModeKind.Floor
                && item.Kind == DecorationCatalogueItemKind.Floor
                && phase7StylesById.ContainsKey(item.ItemId))
            {
                if (surfaceSession?.ActivePreview == null)
                {
                    var begin = floorRange == SurfaceEditScope.WholeRoomFloor
                        ? surfaceSession.BeginWholeRoomFloor()
                        : selectedFloorTarget.HasValue
                            ? surfaceSession.BeginSingleGridFloor(selectedFloorTarget.Value)
                            : default;
                    if (!begin.Succeeded)
                    {
                        return false;
                    }
                }
                var selected = surfaceSession.SelectStyle(item.ItemId).Succeeded;
                if (selected)
                {
                    RefreshSurfacePreviewViews();
                    ShowPhase7ActionForActivePreview();
                }
                return selected;
            }

            if (activeMode == DecorationModeKind.Wall
                && item.Kind == DecorationCatalogueItemKind.WallSurface
                && selectedWallTarget != null
                && phase7StylesById.TryGetValue(item.ItemId, out var wallStyle))
            {
                return TryBeginWallPreview(
                    selectedWallTarget,
                    SurfaceStyleKind.Paint,
                    wallStyle.StyleId);
            }

            if (activeMode == DecorationModeKind.WallDecor
                && item.Kind == DecorationCatalogueItemKind.WallMounted
                && phase7WallDefinitionsById.ContainsKey(item.ItemId)
                && phase7WallMountedLayout != null)
            {
                return TryFindVisibleWallMountedStart(
                        item.ItemId,
                        out var preferredSurfaceId,
                        out var preferredPosition)
                    && TryBeginWallMountedPreview(
                        item.ItemId,
                        preferredSurfaceId,
                        preferredPosition);
            }

            return false;
        }

        private bool TryFindPreferredFunctionalSurfaceAddress(
            DecorationCatalogueItemKind kind,
            string definitionId,
            out SurfaceSlotAddress address)
        {
            address = default;
            var layout = layoutRuntime?.Layout;
            var functionalLayout = layoutRuntime?.FunctionalSurfaceLayout;
            var slots = layoutRuntime?.SurfaceSlotCatalog;
            if (layout == null || functionalLayout == null || slots == null)
            {
                return false;
            }

            SurfaceSlotAddress? firstAddress = null;
            SurfaceSlotAddress? firstValidAddress = null;
            SurfaceSlotAddress? visibleAddress = null;
            var nearestDistance = float.PositiveInfinity;
            foreach (var support in layout.FurnitureInstances
                .OrderBy(instance => instance.InstanceId, StringComparer.Ordinal))
            {
                foreach (var slot in slots.GetForSupport(support.DefinitionId))
                {
                    var candidate = new SurfaceSlotAddress(support.InstanceId, slot.SlotId);
                    firstAddress ??= candidate;
                    var validation = kind == DecorationCatalogueItemKind.PickUpPoint
                        ? functionalLayout.ValidatePickUpCandidate(candidate, null)
                        : functionalLayout.ValidateMountedPreview(
                            "00000000000000000000000000000000",
                            definitionId,
                            candidate,
                            FurnitureRotation.Degrees0,
                            null);
                    if (validation.Succeeded)
                    {
                        // Pick-up keeps its existing initial selection; only equipment gains camera ranking.
                        // 取餐点保持原有起点；新设备优先当前画面中的合法摆放位。
                        if (kind == DecorationCatalogueItemKind.PickUpPoint)
                        {
                            address = candidate;
                            return true;
                        }
                        firstValidAddress ??= candidate;
                        if (TryGetVisibleSlotDistance(candidate, out var distance)
                            && distance < nearestDistance - .001f)
                        {
                            nearestDistance = distance;
                            visibleAddress = candidate;
                        }
                    }
                }
            }

            if (visibleAddress.HasValue || firstValidAddress.HasValue)
            {
                address = visibleAddress ?? firstValidAddress.Value;
                return true;
            }

            if (firstAddress.HasValue)
            {
                address = firstAddress.Value;
                return true;
            }

            var fallbackSupportId = layout.FurnitureInstances
                .OrderBy(instance => instance.InstanceId, StringComparer.Ordinal)
                .Select(instance => instance.InstanceId)
                .FirstOrDefault() ?? "00000000000000000000000000000000";
            address = new SurfaceSlotAddress(fallbackSupportId, "slot.missing");
            return true;
        }

        private bool TryGetVisibleSlotDistance(SurfaceSlotAddress address, out float distance)
        {
            distance = float.PositiveInfinity;
            if (targetCamera == null || !FunctionalSurfaceViewPositioning.TryResolveSlot(
                    address, sceneRegistry, out _, out var marker)) return false;
            var viewport = targetCamera.WorldToViewportPoint(marker.position);
            if (viewport.z < targetCamera.nearClipPlane || viewport.z > targetCamera.farClipPlane
                || viewport.x < 0f || viewport.x > 1f || viewport.y < 0f || viewport.y > 1f) return false;
            var pixels = targetCamera.pixelRect;
            var offset = new Vector2((viewport.x - .5f) * pixels.width, (viewport.y - .5f) * pixels.height);
            distance = offset.sqrMagnitude;
            return !float.IsNaN(distance) && !float.IsInfinity(distance);
        }

        private void HandlePickUpPointRequested()
        {
            if (!isOpen
                || activeMode != DecorationModeKind.Furniture
                || !TryFindPreferredFunctionalSurfaceAddress(
                    DecorationCatalogueItemKind.PickUpPoint,
                    null,
                    out var address))
            {
                return;
            }

            TryBeginFunctionalSurfacePreview(
                DecorationCatalogueItemKind.PickUpPoint,
                null,
                address);
        }

        public void CancelActivePhase7Preview()
        {
            surfaceSession?.Cancel();
            wallMountedSession?.CancelPreview();
            ClearEditingFeedbackIfPreviewEnded();
            RestoreHiddenWallMountedSource();
            wallMountedProjectionView?.ClearPreview();
            wallMountedDisplaySurfaceId = null;
            wallMountedDisplayPosition = default;
            wallSurfaceRegistry?.ClearPreview();
            floorSurfaceGridView?.ClearPreview();
            floorSurfaceGridView?.ClearSelectionFeedback();
            wallSurfaceRegistry?.ClearSelection();
            selectedWallTarget = null;
            RefreshSurfaceCatalogueState();
            wallOcclusionFadeView?.RestoreAllFades();
            if (isOpen && activeMode == DecorationModeKind.Floor)
            {
                ApplyFloorFurnitureFade();
            }
        }

        public bool TryBeginWallMountedPreview(
            string definitionId,
            string preferredSurfaceId,
            WallSlotPosition preferredPosition)
        {
            if (activeMode != DecorationModeKind.WallDecor
                || wallMountedSession == null
                || HasAnyActivePreview())
            {
                ExplainEditingRestriction();
                return false;
            }

            try
            {
                wallMountedSession.BeginNew(
                    definitionId,
                    preferredSurfaceId,
                    preferredPosition);
                var began = wallMountedSession.ActivePreview != null;
                if (began)
                {
                    wallMountedDisplaySurfaceId = wallMountedSession.ActivePreview.SurfaceId;
                    wallMountedDisplayPosition = wallMountedSession.ActivePreview.Position;
                    UpdateWallMountedProjection();
                    ShowPhase7ActionForActivePreview();
                }
                return began;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        public bool TryHandleSceneDrag(DecorationTouchHit currentHit)
        {
            if (activeMode != DecorationModeKind.WallDecor
                || wallMountedSession?.ActivePreview == null)
            {
                return false;
            }

            // Crossing UI is not leaving the wall; keep the pending placement and its fade.
            // 已持有的墙饰拖拽经过按钮时保留原位，真正离墙仍按无效摆放处理。
            if (currentHit.Kind == DecorationTouchHitKind.Ui)
            {
                return false;
            }

            var surfaceId = currentHit.Kind == DecorationTouchHitKind.WallSlot
                ? currentHit.SurfaceId
                : null;
            var position = currentHit.WallSlotPosition ?? default;
            var result = wallMountedSession.MovePreview(surfaceId, position);
            if (!string.IsNullOrEmpty(surfaceId))
            {
                wallMountedDisplaySurfaceId = surfaceId;
                wallMountedDisplayPosition = position;
            }
            UpdateWallMountedProjection();
            ShowPhase7ActionForActivePreview();
            return result.Succeeded;
        }

        public bool TryConfirmPhase7Preview()
        {
            if (activeMode == DecorationModeKind.WallDecor
                && wallMountedSession?.ActivePreview != null)
            {
                var preview = wallMountedSession.ActivePreview;
                var beforeIds = phase7WallMountedLayout.CaptureSnapshot().Instances
                    .Select(item => item.InstanceId).ToArray();
                if (navigationBridge != null && !navigationBridge.CanConfirmWall(preview, out var navigationReason))
                { ShowNavigationRejection(navigationReason); return false; }
                var result = wallMountedSession.ConfirmPreview();
                if (result.Succeeded)
                {
                    wallMountedProjectionView?.ClearPreview();
                    wallMountedDisplaySurfaceId = null;
                    wallMountedDisplayPosition = default;
                    wallOcclusionFadeView?.RestoreAllFades();
                    var instanceId = preview.InstanceId;
                    if (instanceId == null)
                    {
                        instanceId = phase7WallMountedLayout.CaptureSnapshot().Instances
                            .Select(item => item.InstanceId).Single(id => !beforeIds.Contains(id));
                    }
                    SynchronizeWallMountedRepresentation(instanceId);
                    MarkConfirmedLayoutChange();
                    if (navigationBridge != null) navigationBridge.ConfirmedLayoutChanged();
                }
                if (result.Succeeded) ClearEditingFeedbackIfPreviewEnded();
                else ShowPhase7ActionForActivePreview();
                return result.Succeeded;
            }

            if ((activeMode == DecorationModeKind.Floor
                    || activeMode == DecorationModeKind.Wall)
                && surfaceSession?.ActivePreview != null)
            {
                var confirmedPreview = surfaceSession.ActivePreview;
                var confirmedStyleId = confirmedPreview.PreviewStyleId;
                var result = surfaceSession.Confirm();
                if (result.Succeeded && phase7RoomSurfaceLayout != null)
                {
                    MarkConfirmedLayoutChange();
                    wallOcclusionFadeView?.RestoreAllFades();
                    wallSurfaceRegistry?.RenderConfirmed(phase7RoomSurfaceLayout);
                    floorSurfaceGridView?.RenderConfirmed(phase7RoomSurfaceLayout);
                    floorSurfaceGridView?.ClearSelectionFeedback();
                    if (confirmedPreview.Scope == SurfaceEditScope.Wall)
                    {
                        selectedWallTarget = confirmedPreview.TargetWallSurfaceId;
                        catalogueView?.SetSurfaceStates(
                            GetConfirmedWallStyleIds(confirmedPreview.TargetWallSurfaceId), null);
                    }
                    else
                    {
                        catalogueView?.SetSurfaceState(
                            confirmedPreview.Scope == SurfaceEditScope.WholeRoomFloor ? null : confirmedStyleId,
                            null);
                    }

                    if (activeMode == DecorationModeKind.Floor)
                    {
                        ApplyFloorFurnitureFade();
                    }
                }
                if (result.Succeeded) ClearEditingFeedbackIfPreviewEnded();
                else ShowPhase7ActionForActivePreview();
                return result.Succeeded;
            }

            return false;
        }

        private void SeedAuthoredWallMountedItems()
        {
            if (phase7MountedSeeds == null || phase7WallMountedLayout == null) return;
            foreach (var seed in phase7MountedSeeds.Where(item => item != null))
            {
                if (!phase7WallMountedLayout.TryGetInstance(seed.InstanceId, out _))
                {
                    var result = phase7WallMountedLayout.Place(new WallMountedInstance(
                        seed.InstanceId, seed.DefinitionId, seed.SurfaceId,
                        seed.Position, seed.Footprint));
                    if (!result.Succeeded)
                        throw new InvalidOperationException($"Invalid wall-mounted seed '{seed.InstanceId}': {result.FailureReason}.");
                }
                if (wallMountedSceneRegistry != null &&
                    !wallMountedSceneRegistry.TryGet(seed.InstanceId, out _))
                    wallMountedSceneRegistry.Register(seed.InstanceId, seed.gameObject);
            }
        }

        private void SynchronizeWallMountedRepresentation(string instanceId)
        {
            if (phase7WallMountedLayout == null || wallMountedSceneRegistry == null ||
                !phase7WallMountedLayout.TryGetInstance(instanceId, out var item)) return;
            if (!wallMountedSceneRegistry.TryGet(instanceId, out var representation))
            {
                if (!phase7WallDefinitionsById.TryGetValue(item.DefinitionId, out var definition)) return;
                representation = Instantiate(definition.Prefab);
                representation.name = $"WallMounted_{instanceId}";
                wallMountedSceneRegistry.Register(instanceId, representation);
            }
            var authoring = phase7WallAuthoring.First(x => string.Equals(x.SurfaceId, item.SurfaceId, StringComparison.Ordinal));
            representation.transform.SetParent(authoring.transform, false);
            var localMountPoint = new Vector3(
                (item.Position.Column + item.Footprint.Width * .5f) * authoring.SlotSize - authoring.Columns * authoring.SlotSize * .5f,
                item.Position.Row * authoring.SlotSize, 0f);
            representation.transform.SetPositionAndRotation(
                authoring.GetWallMountedWorldPosition(
                    localMountPoint,
                    WallSurfaceAuthoring.WallMountedPlaneEpsilon),
                authoring.transform.rotation * Quaternion.Euler(0f, 180f, 0f));
            representation.transform.localScale = Vector3.one;
            representation.SetActive(true);
            // A just-instantiated Collider otherwise remains at its prefab-space pose
            // until the next physics step, so the first real click can hit the wall behind it.
            Physics.SyncTransforms();
            if (string.Equals(
                    hiddenWallMountedSourceInstanceId,
                    instanceId,
                    StringComparison.Ordinal))
            {
                hiddenWallMountedSourceInstanceId = null;
            }
        }

        private void HideWallMountedSource(string instanceId)
        {
            RestoreHiddenWallMountedSource();
            if (wallMountedSceneRegistry != null
                && wallMountedSceneRegistry.TryGet(instanceId, out var representation))
            {
                representation.SetActive(false);
                hiddenWallMountedSourceInstanceId = instanceId;
            }
        }

        private void RestoreHiddenWallMountedSource()
        {
            if (string.IsNullOrEmpty(hiddenWallMountedSourceInstanceId))
            {
                return;
            }

            if (wallMountedSceneRegistry != null
                && wallMountedSceneRegistry.TryGet(
                    hiddenWallMountedSourceInstanceId,
                    out var representation))
            {
                representation.SetActive(true);
            }
            hiddenWallMountedSourceInstanceId = null;
        }

        private void RefreshSurfacePreviewViews()
        {
            var preview = surfaceSession?.ActivePreview;
            if (preview == null) return;
            wallSurfaceRegistry?.RenderPreview(preview);
            floorSurfaceGridView?.RenderPreview(preview);
            floorSurfaceGridView?.RenderSelectionFeedback(
                preview.Scope == SurfaceEditScope.SingleGridFloor
                    ? preview.SelectedFloorPosition
                    : null,
                preview.PreviewedFloorPositions);
            if (preview.Scope == SurfaceEditScope.Wall)
                SetWallSurfacePreviewStates(preview);
            else
                catalogueView?.SetSurfaceState(
                    preview.Scope == SurfaceEditScope.WholeRoomFloor ? null : preview.UsingStyleId,
                    preview.PreviewStyleId);
        }

        private void UpdateWallMountedProjection()
        {
            if (wallMountedProjectionView == null
                || wallMountedSession?.ActivePreview == null)
            {
                return;
            }

            var preview = wallMountedSession.ActivePreview;
            var authoring = phase7WallAuthoring.FirstOrDefault(item =>
                string.Equals(item.SurfaceId, preview.SurfaceId, StringComparison.Ordinal));
            var displayPreview = preview;
            if (authoring == null)
            {
                authoring = phase7WallAuthoring.FirstOrDefault(item =>
                    string.Equals(item.SurfaceId, wallMountedDisplaySurfaceId, StringComparison.Ordinal));
                if (authoring == null)
                {
                    wallMountedProjectionView.ClearPreview();
                    return;
                }
                displayPreview = preview.WithPlacement(
                    wallMountedDisplaySurfaceId,
                    wallMountedDisplayPosition,
                    WallPlacementResult.Failure(preview.FailureReason));
            }
            else
            {
                wallMountedDisplaySurfaceId = preview.SurfaceId;
                wallMountedDisplayPosition = preview.Position;
            }

            var placement = preview.IsValid
                ? WallPlacementResult.Success()
                : WallPlacementResult.Failure(preview.FailureReason);
            var placementAllowed = preview.IsValid &&
                (navigationBridge == null || navigationBridge.CanPreviewWall(preview));
            wallMountedProjectionView.ShowWallPreview(
                displayPreview,
                authoring,
                placementAllowed,
                PlacementFeedbackMapper.Map(placement),
                phase7WallDefinitionsById.TryGetValue(preview.DefinitionId, out var definition)
                    ? definition.Prefab
                    : null);
            // Keep the displayed wall readable even while the logical target is invalid.
            // 目标暂时丢失时仍显示上一墙位，遮挡淡化也跟随该显示墙面。
            UpdateWallOcclusionFade(authoring.SurfaceId);
        }

        private bool TryFindVisibleWallMountedStart(
            string definitionId,
            out string surfaceId,
            out WallSlotPosition position)
        {
            surfaceId = null;
            position = default;
            if (!phase7WallDefinitionsById.TryGetValue(definitionId, out var definition)
                || phase7WallMountedLayout == null)
                return false;

            var footprint = new WallFootprint(
                definition.FootprintWidth,
                definition.FootprintHeight);
            var found = false;
            var bestVisibilityPenalty = int.MaxValue;
            var bestViewportDistance = float.PositiveInfinity;
            foreach (var authoring in (phase7WallAuthoring ?? Array.Empty<WallSurfaceAuthoring>())
                .Where(item => item != null)
                .OrderBy(item => item.SurfaceId, StringComparer.Ordinal))
            {
                for (var column = 0; column <= authoring.Columns - footprint.Width; column++)
                {
                    for (var row = 0; row <= authoring.Rows - footprint.Height; row++)
                    {
                        var candidate = new WallSlotPosition(column, row);
                        if (!phase7WallMountedLayout.ValidatePlacement(
                                definitionId,
                                authoring.SurfaceId,
                                candidate,
                                footprint).Succeeded)
                            continue;

                        var localCenter = new Vector3(
                            -authoring.Columns * authoring.SlotSize * .5f
                                + (column + footprint.Width * .5f) * authoring.SlotSize,
                            (row + footprint.Height * .5f) * authoring.SlotSize,
                            0f);
                        var worldCenter = authoring.GetWallMountedWorldPosition(
                            localCenter,
                            WallSurfaceAuthoring.WallMountedPlaneEpsilon);
                        var viewport = targetCamera != null
                            ? targetCamera.WorldToViewportPoint(worldCenter)
                            : new Vector3(.5f, .6f, 1f);
                        var visible = viewport.z > 0f
                            && viewport.x >= .05f && viewport.x <= .95f
                            && viewport.y >= .05f && viewport.y <= .95f;
                        var visibilityPenalty = visible ? 0 : 1;
                        var viewportDistance = new Vector2(
                            viewport.x - .5f,
                            viewport.y - .6f).sqrMagnitude;
                        if (!found
                            || visibilityPenalty < bestVisibilityPenalty
                            || (visibilityPenalty == bestVisibilityPenalty
                                && viewportDistance < bestViewportDistance))
                        {
                            found = true;
                            bestVisibilityPenalty = visibilityPenalty;
                            bestViewportDistance = viewportDistance;
                            surfaceId = authoring.SurfaceId;
                            position = candidate;
                        }
                    }
                }
            }
            if (!found)
            {
                foreach (var surface in phase7WallMountedLayout.Surfaces
                    .OrderBy(pair => pair.Key, StringComparer.Ordinal))
                {
                    for (var column = 0; column <= surface.Value.ColumnCount - footprint.Width; column++)
                    for (var row = 0; row <= surface.Value.RowCount - footprint.Height; row++)
                    {
                        var candidate = new WallSlotPosition(column, row);
                        if (!phase7WallMountedLayout.ValidatePlacement(
                                definitionId,
                                surface.Key,
                                candidate,
                                footprint).Succeeded)
                            continue;
                        surfaceId = surface.Key;
                        position = candidate;
                        return true;
                    }
                }
            }
            return found;
        }

        private void UpdateWallOcclusionFade(string surfaceId)
        {
            if (wallOcclusionFadeView == null)
            {
                return;
            }

            try
            {
                var authoring = phase7WallAuthoring?.FirstOrDefault(item => item != null &&
                    string.Equals(item.SurfaceId, surfaceId, StringComparison.Ordinal));
                var renderer = authoring?.GetComponentInChildren<Renderer>(true);
                if (renderer == null)
                {
                    wallOcclusionFadeView.RestoreAllFades();
                    return;
                }
                wallOcclusionFadeView.SetNonDecorationBlockerRoot(
                    floorCollider != null ? floorCollider.transform : null);
                wallOcclusionFadeView.ConfigureTarget(renderer);
                wallOcclusionFadeView.FadeBlockersForTarget();
            }
            catch
            {
                wallOcclusionFadeView.RestoreAllFades();
                throw;
            }
        }

        private void ApplyFloorFurnitureFade()
        {
            if (activeMode != DecorationModeKind.Floor
                || wallOcclusionFadeView == null
                || sceneRegistry == null
                || layoutRuntime?.Layout == null)
            {
                return;
            }

            var representationRoots = new List<Transform>();
            foreach (var instance in layoutRuntime.Layout.FurnitureInstances)
            {
                if (instance != null
                    && sceneRegistry.TryGet(instance.InstanceId, out var representation)
                    && representation != null
                    && representation.activeInHierarchy)
                {
                    representationRoots.Add(representation.transform);
                }
            }

            wallOcclusionFadeView.FadeRepresentations(representationRoots);
        }

        public static bool AcceptsSceneHit(
            DecorationModeKind mode,
            DecorationTouchHitKind hit)
        {
            return mode switch
            {
                DecorationModeKind.Furniture => hit == DecorationTouchHitKind.Furniture
                    || hit == DecorationTouchHitKind.FunctionalSurface
                    || hit == DecorationTouchHitKind.Scene,
                DecorationModeKind.Floor => hit == DecorationTouchHitKind.FloorGrid,
                DecorationModeKind.Wall => hit == DecorationTouchHitKind.WallSurface,
                DecorationModeKind.WallDecor => hit == DecorationTouchHitKind.WallSlot
                    || hit == DecorationTouchHitKind.WallMounted,
                _ => false
            };
        }

        public bool TryChangeMode(DecorationModeKind mode)
        {
            if (!Enum.IsDefined(typeof(DecorationModeKind), mode))
            {
                return false;
            }

            if (EditingModalOwnsInput())
            {
                return false;
            }

            // Reopen through the same presentation path as the arrow, preserving the edit and browsing.
            // 再点当前分类只展开目录，保留 Preview、target 和浏览位置。
            if (mode == activeMode)
            {
                if (isOpen && catalogueView?.IsCatalogueVisible == true && catalogueView.IsCollapsed)
                    catalogueView.ShowCatalogue();
                return true;
            }

            CancelPreviewForModeChange();
            wallOcclusionFadeView?.RestoreAllFades();
            wallSurfaceRegistry?.ClearSelection();
            selectedWallTarget = null;
            activeMode = mode;
            if (activeMode == DecorationModeKind.Floor)
            {
                ApplyFloorFurnitureFade();
            }
            AttachActionBarForActiveMode();
            modeTabsView?.SetActive(mode);
            if (floorRangeView != null)
                floorRangeView.gameObject.SetActive(isOpen && mode == DecorationModeKind.Floor);
            BindCatalogueForActiveMode();
            catalogueView?.ShowCatalogue();
            catalogueView?.SetSheetState(
                DecorationSheetState.Expanded,
                hasActivePreview: false);
            RefreshTargetSelectionInstruction();
            return true;
        }

        private void CancelPreviewForModeChange()
        {
            RetireActivePointerGesture();
            if (session?.ActivePreview != null) CancelActivePreview();
            if (surfaceSession?.ActivePreview != null || wallMountedSession?.ActivePreview != null)
                CancelActivePhase7Preview();
            if (functionalSurfaceSession?.ActivePreview != null) CancelFunctionalSurfacePreview();
            selectedFloorTarget = null;
            floorSurfaceGridView?.ClearSelectionFeedback();
            ClearEditingFeedbackIfPreviewEnded();
        }

        private void RetireActivePointerGesture()
        {
            // Retire the old gesture before changing hit classification to the new mode.
            // Tab/Modal 切换先结束旧 ownership；只清理输入，不丢弃当前 Preview。
            cameraDriver?.StopEdgeAutoPan();
            touchRouter?.CancelGesture();
            mouseSource?.Reset();
            // Keep feeding terminal/empty frames until the old source is fully released.
            // 保留旧设备来源直到全部松开，避免 None gate 跳过清理帧并吞掉下一次触摸。
            if (touchRouter?.IsSuppressingUntilAllTouchesUp != true)
                activePointerDeviceFamily = PointerDeviceFamily.None;
            furnitureDragScreenPositionInitialized = false;
        }

        public bool TryRequestExit()
        {
            if (HasAnyActivePreview())
            {
                RetireActivePointerGesture();
                ExitDiscardConfirmationRequested?.Invoke();
                exitModalView?.Show();
                return false;
            }

            ExitDecorationMode();
            return true;
        }

        public bool TrySelectFloorRange(SurfaceEditScope range)
        {
            if (activeMode != DecorationModeKind.Floor
                || HasAnyActivePreview()
                || (range != SurfaceEditScope.WholeRoomFloor
                    && range != SurfaceEditScope.SingleGridFloor))
            {
                return false;
            }

            floorRange = range;
            selectedFloorTarget = null;
            floorSurfaceGridView?.ClearSelectionFeedback();
            floorRangeView?.SetSelected(range);
            RefreshSurfaceCatalogueState();
            RefreshTargetSelectionInstruction();
            return true;
        }

        public bool TrySelectFloorTarget(GridPosition target)
        {
            if (activeMode != DecorationModeKind.Floor
                || floorRange != SurfaceEditScope.SingleGridFloor
                || HasAnyActivePreview()
                || target.X < 0 || target.X >= 8
                || target.Y < 0 || target.Y >= 8)
            {
                return false;
            }

            selectedFloorTarget = target;
            RefreshSurfaceCatalogueState();
            RefreshTargetSelectionInstruction();
            return true;
        }

        public DecorationSessionState State =>
            session?.State ?? DecorationSessionState.Closed;

        private void Awake()
        {
            TryInitializeStartupRuntime();
        }

        private void OnEnable()
        {
            RebindReadinessPresentation(validationMessageView);
            RebindCataloguePresentation(catalogueView);
            InstallHudListener();
            SyncHudLabel();
            HandleP8RReadinessPresentationChanged();
        }

        private void Update()
        {
            // Presentation follows the existing modal owner; input and transactions remain below.
            // 必要提示只跟随已有 Modal ownership 隐藏/恢复，不参与 pointer 或 Save。
            if (p8rAppearance != null) actionBarView?.SetInstructionModalCovered(EditingModalOwnsInput());
            cashRegisterSideIndicators?.SetCovered(!isOpen || EditingModalOwnsInput()
                || catalogueView != null && catalogueView.SheetState == DecorationSheetState.Expanded);
            if (!isOpen)
            {
                if (pauseCoordinator != null && pauseCoordinator.HasPendingRestore)
                {
                    pauseCoordinator.TryRestorePendingSpeed();
                }

                return;
            }

            if (touchRouter == null)
            {
                return;
            }

            var frame = ReadActivePointerFrame();
            if (activePointerDeviceFamily == PointerDeviceFamily.None)
            {
                ApplyIdleMouseWheelZoom();
                return;
            }

            var ownerBefore = touchRouter.Owner;
            var result = touchRouter.ProcessFrame(
                frame,
                (IDecorationTouchHitClassifier)this);

            if (ownerBefore == DecorationGestureOwner.None
                && result.OriginHit.Kind == DecorationTouchHitKind.Furniture
                && touchRouter.PrimaryTouchId != DecorationTouchRouter.NoTouchId)
            {
                HandleFurnitureBegan(result.OriginHit.FurnitureInstanceId);
            }
            else if (ownerBefore == DecorationGestureOwner.None
                && result.OriginHit.Kind == DecorationTouchHitKind.FunctionalSurface
                && touchRouter.PrimaryTouchId != DecorationTouchRouter.NoTouchId)
            {
                HandleFunctionalSurfaceBegan(result.OriginHit.TargetId);
            }

            RouteTouchResultForActiveMode(result);
            if (ownerBefore != DecorationGestureOwner.Pinch
                && touchRouter.Owner != DecorationGestureOwner.Pinch)
            {
                UpdateActionPresentation();
            }
            if (touchRouter.Owner == DecorationGestureOwner.None
                && !touchRouter.IsSuppressingUntilAllTouchesUp)
            {
                activePointerDeviceFamily = PointerDeviceFamily.None;
            }
        }

        public void RouteTouchResultForActiveMode(DecorationTouchRoutingResult result)
        {
            // Modal UI owns input even if a scene command was produced earlier in this frame.
            // 弹窗打开后不能应用同帧残留的场景命令；Preview 保留给 Continue Editing。
            if (EditingModalOwnsInput())
            {
                cameraDriver?.StopEdgeAutoPan();
                return;
            }

            // Pinch belongs to the camera in every Decoration mode.
            // 双指缩放不改变当前 preview transaction。
            if (result.Owner == DecorationGestureOwner.Pinch)
            {
                RouteTouchResult(result);
                return;
            }

            if (result.TapReleased
                && result.OriginHit.Kind != DecorationTouchHitKind.None
                && !AcceptsSceneHit(activeMode, result.OriginHit.Kind))
            {
                return;
            }

            if (result.SceneDragRequested
                && activeMode != DecorationModeKind.WallDecor)
            {
                return;
            }

            switch (activeMode)
            {
                case DecorationModeKind.Furniture:
                    HandleFurnitureFrame(result);
                    break;
                case DecorationModeKind.Floor:
                    HandleFloorFrame(result);
                    break;
                case DecorationModeKind.Wall:
                    HandleWallFrame(result);
                    break;
                case DecorationModeKind.WallDecor:
                    HandleWallMountedFrame(result);
                    break;
            }
        }

        private void OnDisable()
        {
            cashRegisterSideIndicators?.Hide();
            RebindReadinessPresentation(null);
            RebindCataloguePresentation(null);
            CleanupDecorationMode(validateNavigation: false);
            RemoveHudListener();
            SyncHudLabel();
        }

        private void OnDestroy()
        {
            if (cashRegisterSideIndicators != null)
            {
                cashRegisterSideIndicators.PresentationChanged -= HandleCashRegisterPresentationChanged;
                Destroy(cashRegisterSideIndicators.gameObject);
            }
            CleanupDecorationMode(validateNavigation: false);
            UnsubscribePhase7Ui();
            RemoveHudListener();
        }

        public void EnterDecorationMode()
        {
            if (!isActiveAndEnabled || isOpen || isEntering)
            {
                return;
            }

            isEntering = true;
            catalogueView?.ResetBrowsingMemory();
            activeMode = DecorationModeKind.Furniture;
            AttachActionBarForActiveMode();
            floorRange = SurfaceEditScope.WholeRoomFloor;
            SetPhase7ChromeVisible(true);
            modeTabsView?.SetActive(activeMode);
            floorRangeView?.SetSelected(floorRange);
            selectedFloorTarget = null;
            selectedWallTarget = null;
            cleanupRequired = true;
            try
            {
                EnsureRuntimeDependencies();
                mouseSource?.Reset();
                activePointerDeviceFamily = PointerDeviceFamily.None;

                // Pause first so a rejected request leaves normal Scene input untouched.
                var enteringSpeed = ResolveGameTimeService().CurrentSpeed;
                if (navigationBridge != null) navigationBridge.ConfigureTime(ResolveGameTimeService() as GameTimeService, pauseCoordinator);
                pauseHandle = pauseCoordinator.Acquire(modeView);
                timeControlPanel.SetDecorationPauseLock(true, enteringSpeed);
                sceneInputSuppressionHandle = sceneInteraction.AcquireInputSuppression(this);

                cameraEnabledBeforeEnter = cameraController.enabled;
                cameraStateCaptured = true;
                cameraController.enabled = false;

                if (!viewsConfigured)
                {
                    ConfigureViews();
                    viewsConfigured = true;
                }
                SubscribeViewEvents();
                if (!catalogueBound)
                {
                    catalogueView.Bind(catalogueAsset);
                    catalogueBound = true;
                }
                if (phase7CatalogueBound)
                {
                    BindCatalogueForActiveMode();
                }

                session.Enter();
                modeViewHandle = navigationCoordinator.OpenMainPanel(modeView);
                ClearPreviewPresentation();
                storeModalView.CloseForOwnerShutdown();
                actionBarView.Hide();
                catalogueView.ShowCatalogue();
                if(phase7CatalogueBound)catalogueView.SetSheetState(DecorationSheetState.Expanded,false);
                gridView.ShowGrid(layoutRuntime.Layout.GridSettings);

                isOpen = true;
                hasConfirmedLayoutChanges = false;
                RebuildConfirmedFunctionalSurfaceViews();
                SyncHudLabel();
            }
            catch
            {
                CleanupDecorationMode(validateNavigation: false);
                SyncHudLabel();
                throw;
            }
            finally
            {
                isEntering = false;
            }
        }

        public void ExitDecorationMode()
        {
            CleanupDecorationMode();
            SyncHudLabel();
        }

        // Validation authoring seeds use the same registries and P8 evaluator as confirmed edits.
        public void RefreshConfirmedNavigationPresentation()
        {
            EnsureRuntimeDependencies();
            sceneRegistry.Rebuild(layoutRuntime.Layout.FurnitureInstances);
            RebuildConfirmedFunctionalSurfaceViews();
            PublishConfirmedLayoutMutation();
        }

        public void CancelActivePreview()
        {
            if (!isOpen
                || session?.ActivePreview == null
                || (session.State != DecorationSessionState.PreviewingNewFurniture
                    && session.State != DecorationSessionState.EditingExistingFurniture
                    && session.State != DecorationSessionState.ConfirmingStore))
            {
                return;
            }

            cameraDriver.StopEdgeAutoPan();
            storeModalView.CloseForOwnerShutdown();
            session.CancelPreview();
            sceneRegistry.Rebuild(layoutRuntime.Layout.FurnitureInstances);
            RebuildConfirmedFunctionalSurfaceViews();
            hiddenSourceInstanceId = null;
            ClearPreviewPresentation();
            actionBarView.Hide();
            catalogueView.ShowCatalogue();
        }

        DecorationTouchHit IDecorationTouchHitClassifier.ClassifyBegan(
            int touchId,
            Vector2 screenPosition)
        {
            return ClassifyPrimaryBegan(screenPosition);
        }

        DecorationTouchHit IDecorationTouchHitClassifier.ClassifyCurrent(
            int touchId,
            Vector2 screenPosition)
        {
            return ClassifyPrimaryHit(screenPosition, includeWallPreview: false);
        }

        private void HandleHudToggleClicked()
        {
            if (!isActiveAndEnabled
                || decorationModeButton == null
                || !decorationModeButton.isActiveAndEnabled
                || !decorationModeButton.gameObject.activeInHierarchy
                || !decorationModeButton.interactable)
            {
                return;
            }

            try
            {
                if (isOpen)
                {
                    TryRequestExit();
                }
                else
                {
                    EnterDecorationMode();
                }
            }
            finally
            {
                SyncHudLabel();
            }
        }

        private void InstallHudListener()
        {
            if (decorationModeButton == null)
            {
                hudListenerInstalled = false;
                return;
            }

            decorationModeButton.onClick.RemoveListener(HandleHudToggleClicked);
            decorationModeButton.onClick.AddListener(HandleHudToggleClicked);
            hudListenerInstalled = true;
        }

        private void RemoveHudListener()
        {
            if (hudListenerInstalled && decorationModeButton != null)
            {
                decorationModeButton.onClick.RemoveListener(HandleHudToggleClicked);
            }

            hudListenerInstalled = false;
        }

        private void SyncHudLabel()
        {
            validationMessageView?.SetDecorationMode(isOpen);
            if (decorationModeButtonLabel != null)
            {
                if (p8rAppearance != null)
                {
                    p8rAppearance.Button(decorationModeButtonLabel.GetComponentInParent<Button>(), isOpen ? "exit" : "decorate", iconOnly: true);
                    timeControlPanel?.RefreshP8RModeBadge(isOpen);
                }
                else decorationModeButtonLabel.text = isOpen ? OpenHudLabel : ClosedHudLabel;
            }
        }

        private void EnsureRuntimeDependencies()
        {
            if (layoutRuntime == null
                || contentCatalog == null
                || catalogueAsset == null
                || targetCamera == null
                || cameraSettings == null
                || cameraController == null
                || sceneInteraction == null
                || floorCollider == null
                || gridRoot == null
                || sceneRegistry == null
                || previewView == null
                || gridView == null
                || cameraDriver == null
                || catalogueView == null
                || actionBarView == null
                || storeModalView == null)
            {
                throw new InvalidOperationException(
                    "DecorationModeController references are incomplete.");
            }

            var gameTimeService = ResolveGameTimeService();
            touchSource = ResolveTouchSource();
            mouseSource = ResolveMouseSource();
            if (gameTimeService == null || touchSource == null || mouseSource == null)
            {
                throw new InvalidOperationException(
                    "DecorationModeController requires shared time, Touch, and Mouse services.");
            }

            if (!runtimeBootstrapComplete && !TryInitializeStartupRuntime())
            {
                throw new InvalidOperationException(
                    "Decoration runtime bootstrap references are incomplete.");
            }

            layoutRuntime.Initialize();
            InitializePhase7RuntimeIfConfigured();
            if (layoutRuntime.Layout == null)
            {
                throw new InvalidOperationException("CafeLayout runtime initialization failed.");
            }

            if (gridSpace.Settings == null)
            {
                gridSpace = new DecorationGridSpace(
                    layoutRuntime.Layout.GridSettings,
                    new LayoutBounds(new GridPosition(0, 0), new GridSize(8, 8)));
            }

            session ??= new DecorationSession(
                layoutRuntime.Layout,
                layoutRuntime.FunctionalSurfaceLayout);
            functionalSurfaceSession ??= new FunctionalSurfaceDecorationSession(
                layoutRuntime.FunctionalSurfaceLayout);
            pointerBoundary ??= new UiPointerBoundary();
            navigationCoordinator ??= new UiNavigationCoordinator();
            transitionRunner ??= new UiTransitionRunner(() => false);
            pauseCoordinator ??= new UiPauseCoordinator(gameTimeService);

            sanitizedFurnitureDragOffsetPixels =
                SanitizeNonNegative(furnitureDragOffsetPixels);
            sanitizedFurnitureHoverHeight = SanitizeNonNegative(furnitureHoverHeight);
            touchRouter = new DecorationTouchRouter(
                cameraSettings.DragThresholdPixels,
                sanitizedFurnitureDragOffsetPixels);
        }

        private bool TryInitializeStartupRuntime()
        {
            if (runtimeBootstrapComplete)
            {
                return true;
            }

            // Validate the entire candidate before CafeLayoutRuntime may publish Layout.
            var gameTimeService = ResolveGameTimeService();
            var startupTouchSource = ResolveTouchSource();
            var startupMouseSource = ResolveMouseSource();
            if (layoutRuntime == null
                || contentCatalog == null
                || catalogueAsset == null
                || gameTimeService == null
                || startupTouchSource == null
                || startupMouseSource == null
                || targetCamera == null
                || cameraSettings == null
                || cameraController == null
                || sceneInteraction == null
                || floorCollider == null
                || gridRoot == null
                || furnitureRepresentationRoot == null
                || furniturePreviewRoot == null
                || gridVisualRoot == null
                || gridMaterialTemplate == null
                || uiTheme == null
                || sceneRegistry == null
                || previewView == null
                || gridView == null
                || cameraDriver == null
                || catalogueView == null
                || actionBarView == null
                || storeModalView == null
                || decorationModeButton == null
                || decorationModeButtonLabel == null
                || timeControlPanel == null)
            {
                return false;
            }

            if (!layoutRuntime.UsesContentCatalog(contentCatalog))
            {
                return false;
            }

            layoutRuntime.Initialize();
            InitializePhase7RuntimeIfConfigured();
            var layout = layoutRuntime.Layout;
            if (layout == null)
            {
                return false;
            }

            var candidateGridSpace = new DecorationGridSpace(
                layout.GridSettings,
                new LayoutBounds(new GridPosition(0, 0), new GridSize(8, 8)));

            session ??= new DecorationSession(
                layout,
                layoutRuntime.FunctionalSurfaceLayout);
            functionalSurfaceSession ??= new FunctionalSurfaceDecorationSession(
                layoutRuntime.FunctionalSurfaceLayout);
            pointerBoundary ??= new UiPointerBoundary();
            navigationCoordinator ??= new UiNavigationCoordinator();
            transitionRunner ??= new UiTransitionRunner(() => false);
            pauseCoordinator ??= new UiPauseCoordinator(gameTimeService);
            touchSource = startupTouchSource;
            mouseSource = startupMouseSource;

            // Rebuild is deliberately last: a failed Configure step publishes no formal clone.
            sceneRegistry.Configure(
                contentCatalog,
                furnitureRepresentationRoot,
                candidateGridSpace);
            previewView.Configure(furniturePreviewRoot, candidateGridSpace, uiTheme);
            gridView.Configure(
                gridVisualRoot,
                candidateGridSpace,
                gridMaterialTemplate,
                uiTheme);
            ConfigureViews();
            if (!phase7CatalogueBound)
            {
                if(floorStyleCatalogue!=null&&wallpaperStyleCatalogue!=null&&paintStyleCatalogue!=null&&wainscotingStyleCatalogue!=null&&wallDecorCatalogue!=null&&windowCatalogue!=null)
                {
                    var legacyCategories=DecorationCatalogueModelBuilder.Build(catalogueAsset,floorStyleCatalogue,wallpaperStyleCatalogue,paintStyleCatalogue,wainscotingStyleCatalogue,wallDecorCatalogue,windowCatalogue);
                    phase7CatalogueCategories=ComposeStartupCatalogueCategories(legacyCategories,phase8FurnitureCatalogueAsset);
                    phase7CatalogueBound=true;catalogueView.BindCategories(phase7CatalogueCategories.Where(IsFurnitureTabCategory).ToArray(),item=>TrySelectCatalogueItem(item));
                }
                else catalogueView.Bind(catalogueAsset);
            }
            sceneRegistry.Rebuild(layout.FurnitureInstances);
            if (!sceneRegistry.TryGet(
                    CafeLayoutRuntime.InitialInstanceId,
                    out var initialRepresentation)
                || initialRepresentation == null
                || !initialRepresentation.activeInHierarchy)
            {
                sceneRegistry.Rebuild(Array.Empty<FurnitureInstance>());
                return false;
            }

            gridSpace = candidateGridSpace;
            ConfigurePhase8SceneViewsIfAvailable();
            ConfigurePhase7SceneViewsIfAvailable();
            ConfigureFootprintLightViews();
            viewsConfigured = true;
            catalogueBound = true;
            runtimeBootstrapComplete = true;
            catalogueView.Hide();
            actionBarView.Hide();
            storeModalView.CloseForOwnerShutdown();
            SetPhase7ChromeVisible(false);
            if (p8rAppearance != null) PublishCurrentReadinessFeedback();
            return true;
        }

        private IGameTimeService ResolveGameTimeService()
        {
            return gameTimeServiceOverride
                ?? gameTimeServiceBehaviour as IGameTimeService;
        }

        private IDecorationTouchSource ResolveTouchSource()
        {
            return touchSourceOverride
                ?? touchSourceBehaviour as IDecorationTouchSource;
        }

        private IMouseDecorationInputSource ResolveMouseSource()
        {
            return mouseSourceOverride ?? mouseSourceBehaviour;
        }

        private DecorationTouchFrame ReadActivePointerFrame()
        {
            if (activePointerDeviceFamily == PointerDeviceFamily.Touch)
            {
                return touchSource.ReadFrame();
            }

            if (activePointerDeviceFamily == PointerDeviceFamily.Mouse)
            {
                return mouseSource.ReadFrame();
            }

            var touchFrame = touchSource.ReadFrame();
            if (HasNonTerminalPointer(touchFrame))
            {
                activePointerDeviceFamily = PointerDeviceFamily.Touch;
                return touchFrame;
            }

            if (mouseSource != null)
            {
                var mouseFrame = mouseSource.ReadFrame();
                if (mouseFrame.Touches.Length > 0)
                {
                    activePointerDeviceFamily = PointerDeviceFamily.Mouse;
                    return mouseFrame;
                }
            }

            return touchFrame;
        }

        private static bool HasNonTerminalPointer(DecorationTouchFrame frame)
        {
            for (var index = 0; index < frame.Touches.Length; index++)
            {
                if (!frame.Touches[index].IsTerminal)
                {
                    return true;
                }
            }

            return false;
        }

        private void ApplyIdleMouseWheelZoom()
        {
            if (mouseSource == null || mouseSource.HasActivePointer)
            {
                return;
            }

            var scrollDelta = mouseSource.ReadScrollDelta();
            if (scrollDelta != 0f
                && !EditingModalOwnsInput()
                && !MousePointerOwnsWheel())
            {
                cameraDriver.ApplyWheelZoom(scrollDelta);
            }
        }

        private bool MousePointerOwnsWheel()
        {
            var mouse = Mouse.current;
            if (mouse == null || !IsUiAt(mouse.position.ReadValue())) return false;

            // 只有命中的日报或营业提示接收滚轮 / Informational lists keep passing the wheel through.
            foreach (var hit in uiRaycastResults)
            {
                if (!(hit.module is GraphicRaycaster raycaster) || !raycaster.isActiveAndEnabled || hit.gameObject == null)
                    continue;
                var target = hit.gameObject.transform;
                var report = hit.gameObject.GetComponentInParent<AnimalCafe.Economy.DailyReportView>();
                if (report != null && report.OwnsPanelTarget(target)) return true;
                if (validationMessageView != null && validationMessageView.IsVisible &&
                    validationMessageView.gameObject.activeInHierarchy && target.IsChildOf(validationMessageView.transform))
                    return true;
            }
            return false;
        }

        private void ConfigureViews()
        {
            catalogueView.Configure(pointerBoundary, transitionRunner);
            AttachActionBarForActiveMode();
            actionBarView.Configure(pointerBoundary, transitionRunner);
            storeModalView.Configure(
                navigationCoordinator,
                pauseCoordinator,
                pointerBoundary,
                transitionRunner);
            cameraDriver.Configure(cameraController);
            if (modeTabsView != null || floorRangeView != null || exitModalView != null)
                ConfigurePhase7Ui(modeTabsView, floorRangeView, exitModalView);
        }

        private void ConfigurePhase7SceneViewsIfAvailable()
        {
            if (phase7RoomSurfaceLayout == null || phase7WallAuthoring == null || phase7WallAuthoring.Length != 2)
                return;
            var styles=floorStyleCatalogue.Entries.Concat(wallpaperStyleCatalogue.Entries)
                .Concat(paintStyleCatalogue.Entries).Concat(wainscotingStyleCatalogue.Entries);
            var lookup=new SurfaceStyleLookup(styles);
            if(wallSurfaceRegistry!=null)
            {
                foreach(var authoring in phase7WallAuthoring)
                {
                    var renderer=authoring.transform.Find("WallVisual")?.GetComponent<Renderer>()
                        ?? authoring.GetComponentInChildren<Renderer>();
                    if(renderer==null)continue;
                    var view=authoring.gameObject.GetComponent<WallSurfaceView>()??authoring.gameObject.AddComponent<WallSurfaceView>();
                    view.Configure(authoring,renderer,lookup);
                    if(!wallSurfaceRegistry.TryGet(authoring.SurfaceId,out _))wallSurfaceRegistry.Register(view);
                }
                wallSurfaceRegistry.RenderConfirmed(phase7RoomSurfaceLayout);
            }
            if(floorSurfaceGridView!=null&&floorCollider!=null)
            {
                var template=floorCollider.GetComponentInChildren<Renderer>();
                if(template!=null){floorSurfaceGridView.Configure(gridRoot,gridSpace,template,.01f,lookup);if(projectionValidMaterial!=null)floorSurfaceGridView.ConfigureSelectionFeedback(projectionValidMaterial);floorSurfaceGridView.RenderConfirmed(phase7RoomSurfaceLayout);}
            }
            if(wallMountedProjectionView!=null&&projectionValidMaterial!=null&&projectionInvalidMaterial!=null)
                wallMountedProjectionView.Configure(wallMountedProjectionView.transform,projectionValidMaterial,projectionInvalidMaterial);
        }

        private void ConfigureFootprintLightViews()
        {
            // Serialized prefab references keep the dedicated shader available in Player builds.
            // 从现有 Prefab 取得专用材质，不改 Scene，不替换入口/选中轮廓的共用材质。
            var footprintMaterial = functionalSurfacePreviewPrefab != null
                ? functionalSurfacePreviewPrefab.transform.Find("Footprint")?.GetComponent<Renderer>()?.sharedMaterial
                : null;
            if (footprintMaterial != null && footprintMaterial.HasProperty("_FootprintOpacity"))
            {
                gridView?.ConfigureFootprintLight(footprintMaterial);
                wallMountedProjectionView?.ConfigureFootprintLight(footprintMaterial);
            }
        }

        private void ConfigurePhase8SceneViewsIfAvailable()
        {
            if (surfaceMountedSceneRegistry != null
                && surfaceMountedRepresentationRoot != null)
            {
                surfaceMountedSceneRegistry.Configure(
                    contentCatalog,
                    sceneRegistry,
                    surfaceMountedRepresentationRoot);
            }

            if (surfaceMountedPreviewView != null
                && functionalSurfacePreviewRoot != null
                && functionalSurfacePreviewPrefab != null)
            {
                surfaceMountedPreviewView.Configure(
                    contentCatalog,
                    sceneRegistry,
                    functionalSurfacePreviewRoot,
                    functionalSurfacePreviewPrefab,
                    uiTheme);
            }

            if (pickUpPointIndicatorView != null
                && pickUpPointIndicatorRoot != null
                && pickUpPointIndicatorPrefab != null)
            {
                pickUpPointIndicatorView.Configure(
                    sceneRegistry,
                    pickUpPointIndicatorRoot,
                    pickUpPointIndicatorPrefab,
                    uiTheme);
            }

            if (interactionAnchorDebugView != null
                && interactionAnchorDebugRoot != null
                && employeeAnchorDebugMaterial != null
                && customerAnchorDebugMaterial != null)
            {
                interactionAnchorDebugView.Configure(
                    interactionAnchorDebugRoot,
                    gridSpace,
                    employeeAnchorDebugMaterial,
                    customerAnchorDebugMaterial);
            }

            RebuildConfirmedFunctionalSurfaceViews();
            RefreshInteractionAnchorDebugView();
        }

        private static IReadOnlyList<DecorationCategoryModel> ComposeStartupCatalogueCategories(
            IReadOnlyList<DecorationCategoryModel> legacyCategories,
            DecorationCatalogueAsset phase8FurnitureCatalogue)
        {
            if (legacyCategories == null)
            {
                throw new ArgumentNullException(nameof(legacyCategories));
            }

            if (phase8FurnitureCatalogue == null)
            {
                return legacyCategories;
            }

            return DecorationCatalogueModelBuilder.BuildFurnitureTab(phase8FurnitureCatalogue)
                .Concat(legacyCategories.Where(category =>
                    !string.Equals(category.CategoryId, "furniture", StringComparison.Ordinal)))
                .ToArray();
        }

        private static bool IsFurnitureTabCategory(DecorationCategoryModel category)
        {
            return category != null
                && (string.Equals(category.CategoryId, "furniture", StringComparison.Ordinal)
                    || string.Equals(category.CategoryId, "cash-register", StringComparison.Ordinal)
                    || string.Equals(category.CategoryId, "coffee-machine", StringComparison.Ordinal));
        }

        private void SubscribeViewEvents()
        {
            UnsubscribeViewEvents();
            catalogueView.Selected += HandleLegacyCatalogueSelected;
            catalogueView.PickUpPointRequested += HandlePickUpPointRequested;
            catalogueView.ReturnToEditingRequested += HandleReturnToEditingRequested;
            catalogueView.StateChanged += HandleCatalogueStateChanged;
            actionBarView.RotateRequested += HandleRotateRequested;
            actionBarView.UndoLastRequested += HandleUndoLastRequested;
            actionBarView.ApplyAllRequested += HandleApplyAllRequested;
            actionBarView.ConfirmRequested += HandleConfirmRequested;
            actionBarView.CancelRequested += HandleCancelRequested;
            actionBarView.StoreRequested += HandleStoreRequested;
            actionBarView.InstructionPresentationChanged += HandleInstructionPresentationChanged;
            storeModalView.ConfirmRequested += HandleStoreConfirmRequested;
            storeModalView.DismissRequested += HandleStoreDismissRequested;
            storeModalView.PresentationClosed += HandleStorePresentationClosed;
            viewEventsSubscribed = true;
        }

        private void UnsubscribeViewEvents()
        {
            if (!viewEventsSubscribed)
            {
                return;
            }

            if (catalogueView != null)
            {
                catalogueView.Selected -= HandleLegacyCatalogueSelected;
                catalogueView.PickUpPointRequested -= HandlePickUpPointRequested;
                catalogueView.ReturnToEditingRequested -= HandleReturnToEditingRequested;
                catalogueView.StateChanged -= HandleCatalogueStateChanged;
            }

            if (actionBarView != null)
            {
                actionBarView.RotateRequested -= HandleRotateRequested;
                actionBarView.UndoLastRequested -= HandleUndoLastRequested;
                actionBarView.ApplyAllRequested -= HandleApplyAllRequested;
                actionBarView.ConfirmRequested -= HandleConfirmRequested;
                actionBarView.CancelRequested -= HandleCancelRequested;
                actionBarView.StoreRequested -= HandleStoreRequested;
                actionBarView.InstructionPresentationChanged -= HandleInstructionPresentationChanged;
            }

            if (storeModalView != null)
            {
                storeModalView.ConfirmRequested -= HandleStoreConfirmRequested;
                storeModalView.DismissRequested -= HandleStoreDismissRequested;
                storeModalView.PresentationClosed -= HandleStorePresentationClosed;
            }

            viewEventsSubscribed = false;
        }

        private void SubscribePhase7Ui()
        {
            if (modeTabsView != null)
            {
                modeTabsView.ModeRequested -= TryChangeMode;
                modeTabsView.ModeRequested += TryChangeMode;
            }
            if (floorRangeView != null)
            {
                floorRangeView.RangeRequested -= TrySelectFloorRange;
                floorRangeView.RangeRequested += TrySelectFloorRange;
            }
            if (exitModalView != null)
            {
                exitModalView.ContinueEditingRequested -= HandleContinueEditingRequested;
                exitModalView.ContinueEditingRequested += HandleContinueEditingRequested;
                exitModalView.DiscardChangesRequested -= HandleDiscardChangesRequested;
                exitModalView.DiscardChangesRequested += HandleDiscardChangesRequested;
            }
        }

        private void UnsubscribePhase7Ui()
        {
            if (modeTabsView != null)
            {
                modeTabsView.ModeRequested -= TryChangeMode;
            }
            if (floorRangeView != null)
            {
                floorRangeView.RangeRequested -= TrySelectFloorRange;
            }
            if (exitModalView != null)
            {
                exitModalView.ContinueEditingRequested -= HandleContinueEditingRequested;
                exitModalView.DiscardChangesRequested -= HandleDiscardChangesRequested;
            }
        }

        private void HandleContinueEditingRequested()
        {
            // The modal owns closing itself. Live transactions remain untouched.
        }

        private void HandleDiscardChangesRequested()
        {
            CancelActivePhase7Preview();
            CancelFunctionalSurfacePreview();
            if (session?.ActivePreview != null)
            {
                CancelActivePreview();
            }
            ExitDecorationMode();
        }

        private void HandleCatalogueStateChanged(DecorationCatalogueState state)
        {
            if (!isOpen)
            {
                return;
            }

            PresentCurrentEditingFeedback();
            if (functionalSurfaceSession != null && wallMountedSession?.ActivePreview != null)
            {
                if (state == DecorationCatalogueState.Expanded) actionBarView?.Hide();
                else if (state == DecorationCatalogueState.Collapsed) ShowPhase7ActionForActivePreview();
                return;
            }

            if (functionalSurfaceSession?.ActivePreview != null)
            {
                if (state == DecorationCatalogueState.Expanded)
                {
                    actionBarView.Hide();
                }
                else if (state == DecorationCatalogueState.Collapsed)
                {
                    RefreshFunctionalSurfacePreviewViews();
                }
                return;
            }

            if (session?.ActivePreview == null)
            {
                return;
            }

            if (state == DecorationCatalogueState.Expanded)
            {
                actionBarView.Hide();
            }
            else if (state == DecorationCatalogueState.Collapsed
                     && (session.State == DecorationSessionState.PreviewingNewFurniture
                         || session.State == DecorationSessionState.EditingExistingFurniture))
            {
                ShowActionForActivePreview(preserveEditingFeedback: true);
            }
        }

        private void HandleP8RCataloguePresentationSettled()
        {
            // Final sheet bounds must reach floating actions before the player's next press.
            // 在动画结束事件更新边界，避免下一次按下时按钮才突然移位。
            if (p8rAppearance != null) UpdateActionPresentation();
        }

        private void RebindCataloguePresentation(DecorationCatalogueView view)
        {
            if (subscribedCataloguePresentation == view) return;
            if (subscribedCataloguePresentation != null) subscribedCataloguePresentation.PresentationSettled -= HandleP8RCataloguePresentationSettled;
            subscribedCataloguePresentation = view;
            if (subscribedCataloguePresentation != null) subscribedCataloguePresentation.PresentationSettled += HandleP8RCataloguePresentationSettled;
        }

        private void HandleCatalogueSelected(FurnitureDefinitionAsset definition)
        {
            if (!isOpen
                || activeMode != DecorationModeKind.Furniture
                || HasAnyActivePreview()
                || session.State != DecorationSessionState.BrowsingCatalogue
                || definition == null
                || definition.Prefab == null
                || !TryProjectScreenToGrid(targetCamera.pixelRect.center, out var position))
            {
                return;
            }

            cameraDriver.StopEdgeAutoPan();
            storeModalView.CloseForOwnerShutdown();
            session.BeginNew(definition.DefinitionId, position);
            hiddenSourceInstanceId = null;
            catalogueView.ShowCollapsedHandle();
            SyncActivePreviewPresentation();
            ShowActionForActivePreview();
        }

        private void HandleLegacyCatalogueSelected(FurnitureDefinitionAsset definition)
        {
            // Typed rows also raise legacy Selected. A successful first callback already collapsed
            // the sheet; do not mislabel that internal second callback as a blocked player action.
            if (HasAnyActivePreview() && catalogueView?.State == DecorationCatalogueState.Expanded)
                ExplainEditingRestriction();
            HandleCatalogueSelected(definition);
        }

        private void HandleFurnitureBegan(string instanceId)
        {
            if (!isOpen
                || activeMode != DecorationModeKind.Furniture
                || functionalSurfaceSession?.ActivePreview != null
                || surfaceSession?.ActivePreview != null
                || wallMountedSession?.ActivePreview != null
                || string.IsNullOrEmpty(instanceId)
                || session.State == DecorationSessionState.ConfirmingStore)
            {
                return;
            }

            var current = session.ActivePreview;
            if (current != null
                && !current.IsNew
                && string.Equals(
                    current.SourceInstanceId,
                    instanceId,
                    StringComparison.Ordinal))
            {
                return;
            }

            cameraDriver.StopEdgeAutoPan();
            storeModalView.CloseForOwnerShutdown();
            if (hiddenSourceInstanceId != null)
            {
                sceneRegistry.Rebuild(layoutRuntime.Layout.FurnitureInstances);
                RebuildConfirmedFunctionalSurfaceViews();
                hiddenSourceInstanceId = null;
            }

            var result = session.BeginExisting(instanceId);
            if (!result.Succeeded)
            {
                ClearPreviewPresentation();
                actionBarView.Hide();
                catalogueView.ShowCatalogue();
                return;
            }

            if (!sceneRegistry.SetRepresentationVisible(instanceId, false))
            {
                session.CancelPreview();
                ClearPreviewPresentation();
                actionBarView.Hide();
                catalogueView.ShowCatalogue();
                return;
            }

            hiddenSourceInstanceId = instanceId;
            catalogueView.ShowCollapsedHandle();
            SyncActivePreviewPresentation();
            ShowActionForActivePreview();
        }

        private void HandleFunctionalSurfaceBegan(string instanceId)
        {
            if (!isOpen
                || activeMode != DecorationModeKind.Furniture
                || string.IsNullOrEmpty(instanceId)
                || HasAnyActivePreview())
            {
                return;
            }

            var functionalLayout = layoutRuntime?.FunctionalSurfaceLayout;
            if (functionalLayout == null)
            {
                return;
            }

            var kind = functionalLayout.MountedInstances.Any(instance =>
                string.Equals(instance.InstanceId, instanceId, StringComparison.Ordinal))
                ? FunctionalSurfacePreviewKind.MountedEquipment
                : functionalLayout.PickUpPoints.Any(point =>
                    string.Equals(point.InstanceId, instanceId, StringComparison.Ordinal))
                    ? FunctionalSurfacePreviewKind.PickUpPoint
                    : (FunctionalSurfacePreviewKind?)null;
            if (!kind.HasValue)
            {
                return;
            }

            cameraDriver?.StopEdgeAutoPan();
            storeModalView?.CloseForOwnerShutdown();
            if (TryBeginExistingFunctionalSurfacePreview(kind.Value, instanceId))
            {
                catalogueView?.ShowCollapsedHandle();
            }
        }

        private void ApplyPreviewMove(GridPosition position)
        {
            if (!CanMutatePreview())
            {
                return;
            }

            position = ClampPreviewPositionToBounds(position);
            if (session.ActivePreview.ProposedPosition == position)
            {
                return;
            }

            var result = session.MovePreview(position);
            SyncActivePreviewPresentation();
            ShowActionForResult(result);
        }

        private GridPosition ClampPreviewPositionToBounds(GridPosition position)
        {
            var preview = session?.ActivePreview;
            if (preview == null)
            {
                return position;
            }

            var footprint = layoutRuntime.Layout.GetFurnitureFootprintCells(
                preview.DefinitionId,
                new GridPosition(0, 0),
                preview.ProposedRotation);
            var maximumX = 0;
            var maximumY = 0;
            for (var index = 0; index < footprint.Count; index++)
            {
                maximumX = Math.Max(maximumX, footprint[index].X);
                maximumY = Math.Max(maximumY, footprint[index].Y);
            }

            var bounds = gridSpace.Bounds;
            var maximumPositionX = checked(
                bounds.Origin.X + bounds.Size.Width - 1 - maximumX);
            var maximumPositionY = checked(
                bounds.Origin.Y + bounds.Size.Height - 1 - maximumY);
            return new GridPosition(
                Math.Clamp(position.X, bounds.Origin.X, maximumPositionX),
                Math.Clamp(position.Y, bounds.Origin.Y, maximumPositionY));
        }

        private void HandleRotateRequested()
        {
            if (functionalSurfaceSession?.ActivePreview != null)
            {
                if (CanAcceptActionBarRequest())
                {
                    TryRotateFunctionalSurfacePreview();
                }
                return;
            }

            if (activeMode == DecorationModeKind.Floor
                && surfaceSession?.ActivePreview != null)
            {
                surfaceSession.RotateFloor();
                RefreshSurfacePreviewViews();
                ShowPhase7ActionForActivePreview();
                return;
            }
            if (activeMode != DecorationModeKind.Furniture)
            {
                return;
            }

            if (!CanMutatePreview())
            {
                return;
            }

            if (!CanAcceptActionBarRequest())
            {
                ShowActionForActivePreview();
                return;
            }

            cameraDriver.StopEdgeAutoPan();
            var result = session.RotatePreview();
            SyncActivePreviewPresentation();
            ShowActionForResult(result);
        }

        private void HandleUndoLastRequested()
        {
            if (activeMode != DecorationModeKind.Floor
                || surfaceSession?.ActivePreview == null)
            {
                return;
            }

            surfaceSession.UndoLast();
            RefreshSurfacePreviewViews();
            ShowPhase7ActionForActivePreview();
        }

        private void HandleApplyAllRequested()
        {
            if ((activeMode != DecorationModeKind.Floor
                    && activeMode != DecorationModeKind.Wall)
                || surfaceSession?.ActivePreview == null)
            {
                return;
            }

            surfaceSession.ApplyAll();
            RefreshSurfacePreviewViews();
            ShowPhase7ActionForActivePreview();
        }

        private void HandleConfirmRequested()
        {
            if (functionalSurfaceSession?.ActivePreview != null)
            {
                if (CanAcceptActionBarRequest()
                    && TryConfirmFunctionalSurfacePreview())
                {
                    actionBarView?.Hide();
                    catalogueView?.ShowCollapsedHandle();
                    catalogueView?.SetSheetState(
                        DecorationSheetState.CompactPreview,
                        hasActivePreview: false);
                }
                return;
            }

            if (activeMode != DecorationModeKind.Furniture)
            {
                if (TryConfirmPhase7Preview())
                {
                    actionBarView?.Hide();
                    if (activeMode == DecorationModeKind.WallDecor)
                    {
                        // Match Furniture: once the ghost becomes a committed scene
                        // object, leave the scene unobstructed for an immediate reselect.
                        catalogueView?.ShowCollapsedHandle();
                        catalogueView?.SetSheetState(
                            DecorationSheetState.CompactPreview,
                            hasActivePreview: false);
                    }
                    else
                    {
                        catalogueView?.ShowCatalogue();
                        catalogueView?.SetSheetState(
                            DecorationSheetState.Expanded,
                            hasActivePreview: false);
                    }
                }
                return;
            }

            if (!CanMutatePreview())
            {
                return;
            }

            if (!CanAcceptActionBarRequest())
            {
                ShowActionForActivePreview();
                return;
            }

            if (navigationBridge != null && !navigationBridge.CanConfirmFurniture(session.ActivePreview, out var navigationReason))
            { ShowNavigationRejection(navigationReason); return; }
            cameraDriver.StopEdgeAutoPan();
            var result = session.ConfirmPreview();
            if (!result.Succeeded)
            {
                SyncActivePreviewPresentation();
                catalogueView.ShowCollapsedHandle();
                storeModalView.CloseForOwnerShutdown();
                ShowActionForResult(result);
                return;
            }

            storeModalView.CloseForOwnerShutdown();
            actionBarView.Hide();
            ClearPreviewPresentation();
            sceneRegistry.Rebuild(layoutRuntime.Layout.FurnitureInstances);
            PublishConfirmedLayoutMutation();
            hiddenSourceInstanceId = null;
            // Keep the catalogue compact after placement so the committed furniture
            // remains immediately selectable for another adjustment.
            catalogueView.ShowCollapsedHandle();
        }

        private void HandleCancelRequested()
        {
            if (functionalSurfaceSession?.ActivePreview != null)
            {
                if (CanAcceptActionBarRequest())
                {
                    CancelFunctionalSurfacePreview();
                    catalogueView?.ShowCatalogue();
                    catalogueView?.SetSheetState(
                        DecorationSheetState.Expanded,
                        hasActivePreview: false);
                }
                return;
            }

            if (activeMode != DecorationModeKind.Furniture)
            {
                CancelActivePhase7Preview();
                actionBarView?.Hide();
                catalogueView?.ShowCatalogue();
                catalogueView?.SetSheetState(
                    DecorationSheetState.Expanded,
                    hasActivePreview: false);
                RefreshTargetSelectionInstruction();
                return;
            }

            if (!CanMutatePreview())
            {
                return;
            }

            if (!CanAcceptActionBarRequest())
            {
                ShowActionForActivePreview();
                return;
            }

            CancelActivePreview();
        }

        private void HandleStoreRequested()
        {
            if (functionalSurfaceSession?.ActivePreview != null)
            {
                var functionalPreview = functionalSurfaceSession.ActivePreview;
                if (!isOpen || functionalPreview.IsNew
                    || functionalSurfaceStoreConfirmationPending
                    || storeModalView == null || !CanAcceptActionBarRequest())
                {
                    return;
                }

                functionalSurfaceStoreConfirmationPending = true;
                cameraDriver?.StopEdgeAutoPan();
                actionBarView?.Hide();
                catalogueView?.Hide();
                catalogueView?.SetSheetState(
                    DecorationSheetState.Hidden,
                    hasActivePreview: true);
                storeModalView.ShowFunctionalSurface(
                    functionalPreview.Kind == FunctionalSurfacePreviewKind.PickUpPoint
                        ? DecorationCatalogueItemKind.PickUpPoint
                        : ResolveMountedCatalogueKind(functionalPreview.DefinitionId));
                return;
            }

            if (activeMode == DecorationModeKind.WallDecor)
            {
                var wallPreview = wallMountedSession?.ActivePreview;
                if (!isOpen || wallPreview == null || !wallPreview.IsExisting
                    || wallPreview.IsStoreConfirmationPending
                    || !CanAcceptActionBarRequest())
                {
                    return;
                }

                if (!wallMountedSession.BeginStoreConfirmation())
                {
                    return;
                }

                if (!phase7WallDefinitionsById.TryGetValue(
                        wallPreview.DefinitionId, out var wallDefinition))
                {
                    wallMountedSession.DismissStoreConfirmation();
                    ShowPhase7ActionForActivePreview();
                    return;
                }

                catalogueView?.Hide();
                catalogueView?.SetSheetState(
                    DecorationSheetState.Hidden,
                    hasActivePreview: true);
                storeModalView.ShowWallMounted(wallDefinition);
                return;
            }

            var preview = session?.ActivePreview;
            if (!isOpen
                || session.State != DecorationSessionState.EditingExistingFurniture
                || preview == null
                || preview.IsNew)
            {
                return;
            }

            if (!CanAcceptActionBarRequest())
            {
                ShowActionForActivePreview();
                return;
            }

            cameraDriver.StopEdgeAutoPan();
            // Read the same support contents as ConfirmStore before offering a destructive confirmation.
            // 只读预检查复用domain支持关系；正式事务仍保留自己的最终检查。
            var blockers = layoutRuntime?.FunctionalSurfaceLayout?.GetContentIdsForSupport(preview.SourceInstanceId);
            if (blockers != null && blockers.Count > 0)
            {
                storeModalView.ShowBlockedContents(GetSupportStoreContents(blockers));
                return;
            }
            if (!session.BeginStoreConfirmation())
            {
                return;
            }

            if (!contentCatalog.TryGetDefinitionAsset(
                preview.DefinitionId,
                out var definition))
            {
                session.DismissStoreConfirmation();
                ShowActionForActivePreview();
                return;
            }

            catalogueView.Hide();
            storeModalView.Show(definition);
        }

        private void HandleStorePresentationClosed()
        {
            if (p8rAppearance != null && isOpen && isActiveAndEnabled)
                UpdateActionPresentation();
        }

        private void HandleStoreDismissRequested()
        {
            if (functionalSurfaceStoreConfirmationPending)
            {
                functionalSurfaceStoreConfirmationPending = false;
                if (isOpen && functionalSurfaceSession?.ActivePreview != null)
                {
                    ShowFunctionalSurfacePreviewChrome();
                    RefreshFunctionalSurfacePreviewViews();
                }
                return;
            }

            if (activeMode == DecorationModeKind.WallDecor
                && wallMountedSession?.ActivePreview?.IsStoreConfirmationPending == true)
            {
                wallMountedSession.DismissStoreConfirmation();
                catalogueView?.ShowCollapsedHandle();
                catalogueView?.SetSheetState(
                    DecorationSheetState.CompactPreview,
                    hasActivePreview: true);
                ShowPhase7ActionForActivePreview();
                return;
            }

            if (!isOpen
                || session.State != DecorationSessionState.ConfirmingStore
                || session.ActivePreview == null)
            {
                return;
            }

            cameraDriver.StopEdgeAutoPan();
            session.DismissStoreConfirmation();
            catalogueView.ShowCollapsedHandle();
            ShowActionForActivePreview(preserveEditingFeedback: true);
        }

        private void HandleStoreConfirmRequested()
        {
            if (functionalSurfaceStoreConfirmationPending)
            {
                functionalSurfaceStoreConfirmationPending = false;
                if (!isOpen || functionalSurfaceSession?.ActivePreview == null)
                {
                    return;
                }

                if (TryStoreFunctionalSurfacePreview())
                {
                    catalogueView?.ShowCatalogue();
                    catalogueView?.SetSheetState(
                        DecorationSheetState.Expanded,
                        hasActivePreview: false);
                }
                else
                {
                    ShowFunctionalSurfacePreviewChrome();
                    RefreshFunctionalSurfacePreviewViews();
                }
                return;
            }

            if (activeMode == DecorationModeKind.WallDecor
                && wallMountedSession?.ActivePreview?.IsStoreConfirmationPending == true)
            {
                var instanceId = wallMountedSession.ActivePreview.InstanceId;
                var wallStoreResult = wallMountedSession.ConfirmStore();
                if (!wallStoreResult.Succeeded)
                {
                    wallMountedSession.DismissStoreConfirmation();
                    ShowPhase7ActionForActivePreview();
                    return;
                }

                wallMountedProjectionView?.ClearPreview();
                wallMountedDisplaySurfaceId = null;
                wallMountedDisplayPosition = default;
                wallOcclusionFadeView?.RestoreAllFades();
                wallMountedSceneRegistry?.Remove(instanceId, destroyRepresentation: true);
                MarkConfirmedLayoutChange();
                if (navigationBridge != null) navigationBridge.ConfirmedLayoutChanged();
                ClearEditingFeedbackIfPreviewEnded();
                if (string.Equals(
                        hiddenWallMountedSourceInstanceId,
                        instanceId,
                        StringComparison.Ordinal))
                {
                    hiddenWallMountedSourceInstanceId = null;
                }
                actionBarView?.Hide();
                catalogueView?.ShowCatalogue();
                catalogueView?.SetSheetState(
                    DecorationSheetState.Expanded,
                    hasActivePreview: false);
                return;
            }

            if (!isOpen
                || session.State != DecorationSessionState.ConfirmingStore
                || session.ActivePreview == null)
            {
                return;
            }

            cameraDriver.StopEdgeAutoPan();
            var result = session.ConfirmStore();
            var storeBlockerContentIds = session.ActivePreview?.StoreBlockerContentIds
                ?.ToArray() ?? Array.Empty<string>();
            if (!result.Succeeded)
            {
                session.DismissStoreConfirmation();
                catalogueView.ShowCollapsedHandle();
                SyncActivePreviewPresentation();
                ShowActionForResult(result);
                if (functionalSurfaceSession != null)
                    SetEditingFeedback(GetEditingFurnitureName(session.ActivePreview.DefinitionId, "家具"),
                        GetSupportStorePlayerMessage(result, storeBlockerContentIds), true, storeBlockerContentIds);
                return;
            }

            actionBarView.Hide();
            ClearPreviewPresentation();
            sceneRegistry.Rebuild(layoutRuntime.Layout.FurnitureInstances);
            PublishConfirmedLayoutMutation();
            hiddenSourceInstanceId = null;
            catalogueView.ShowCatalogue();
        }

        private string GetSupportStorePlayerMessage(
            PlacementResult result,
            IReadOnlyList<string> blockerContentIds)
        {
            var message = p8rAppearance != null ? p8rAppearance.Text("placement." + result.FailureReason)
                : PlacementFeedbackMapper.GetPlayerMessage(result);
            var functionalLayout = layoutRuntime?.FunctionalSurfaceLayout;
            if (result.FailureReason != PlacementFailureReason.Blocked
                || blockerContentIds == null || blockerContentIds.Count == 0
                || functionalLayout == null)
            {
                return message;
            }

            var cashRegisters = 0;
            var coffeeMachines = 0;
            var pickUpPoints = 0;
            foreach (var contentId in blockerContentIds)
            {
                var mounted = functionalLayout.MountedInstances.FirstOrDefault(instance =>
                    string.Equals(instance.InstanceId, contentId, StringComparison.Ordinal));
                if (mounted != null)
                {
                    if (contentCatalog == null
                        || !contentCatalog.TryGetDefinitionAsset(mounted.DefinitionId, out var definition)
                        || (definition.FunctionType != FurnitureFunctionType.CashRegister
                            && definition.FunctionType != FurnitureFunctionType.CoffeeMachine))
                    {
                        return message;
                    }

                    if (ResolveMountedCatalogueKind(mounted.DefinitionId)
                        == DecorationCatalogueItemKind.CoffeeMachine)
                    {
                        coffeeMachines++;
                    }
                    else
                    {
                        cashRegisters++;
                    }
                }
                else if (functionalLayout.PickUpPoints.Any(point =>
                    string.Equals(point.InstanceId, contentId, StringComparison.Ordinal)))
                {
                    pickUpPoints++;
                }
                else
                {
                    return message;
                }
            }

            // Keep IDs detached for diagnostics; show only recognizable types and counts.
            // 玩家看到需要先移除的内容清单，内部 IDs 仍独立保留用于诊断。
            var contents = new List<string>(3);
            if (p8rAppearance != null)
            {
                if (cashRegisters > 0) contents.Add(p8rAppearance.Text("item.cash_register") + " (" + cashRegisters + ")");
                if (coffeeMachines > 0) contents.Add(p8rAppearance.Text("item.coffee_machine") + " (" + coffeeMachines + ")");
                if (pickUpPoints > 0) contents.Add(p8rAppearance.Text("catalogue.pickup") + " (" + pickUpPoints + ")");
                return message + ": " + string.Join(", ", contents);
            }
            if (cashRegisters > 0) contents.Add($"收银机（{cashRegisters}）");
            if (coffeeMachines > 0) contents.Add($"咖啡机（{coffeeMachines}）");
            if (pickUpPoints > 0) contents.Add($"取餐点（{pickUpPoints}）");
            return message + "，" + string.Join("，", contents);
        }

        private string GetSupportStoreContents(IReadOnlyList<string> blockerIds)
        {
            var layout = layoutRuntime.FunctionalSurfaceLayout;
            var names = new List<string>();
            foreach (var id in blockerIds)
            {
                var mounted = layout.MountedInstances.FirstOrDefault(item => item.InstanceId == id);
                if (mounted != null)
                {
                    var fallback = "Item";
                    if (contentCatalog.TryGetDefinitionAsset(mounted.DefinitionId, out var definition))
                        fallback = definition.FunctionType == FurnitureFunctionType.CashRegister ? "Cash Register"
                            : definition.FunctionType == FurnitureFunctionType.CoffeeMachine ? "Coffee Machine" : definition.DisplayName;
                    names.Add(p8rAppearance != null ? p8rAppearance.ItemName(mounted.DefinitionId, fallback) : fallback);
                }
                else if (layout.PickUpPoints.Any(item => item.InstanceId == id))
                    names.Add(p8rAppearance != null ? p8rAppearance.Text("catalogue.pickup") : "Pickup Point");
            }
            return string.Join("\n", names.GroupBy(name => name).Select(group => "· " + group.Key + " ×" + group.Count()));
        }

        private bool CanMutatePreview()
        {
            return isOpen
                && session?.ActivePreview != null
                && (session.State == DecorationSessionState.PreviewingNewFurniture
                    || session.State == DecorationSessionState.EditingExistingFurniture);
        }

        private bool CanAcceptActionBarRequest()
        {
            if (touchRouter == null)
            {
                return true;
            }

            return touchRouter.Owner == DecorationGestureOwner.None
                || touchRouter.Owner == DecorationGestureOwner.Ui;
        }

        private void ShowActionForActivePreview(bool preserveEditingFeedback = false)
        {
            var preview = session.ActivePreview;
            var message = currentEditingMessage;
            var invalid = currentEditingInvalid;
            var diagnosticIds = EditingDiagnosticIds;
            ShowActionForResult(preview.PlacementResult);
            // Collapsing a sheet or dismissing a modal changes chrome, not the last operation result.
            // 收起目录/关闭弹窗只恢复 UI，不能用旧 placement validity 覆盖 Store 失败原因。
            if (preserveEditingFeedback && !string.IsNullOrEmpty(message))
            {
                currentEditingMessage = message;
                currentEditingInvalid = invalid;
                EditingDiagnosticIds = diagnosticIds;
                PresentCurrentEditingFeedback();
            }
        }

        private void ShowPhase7ActionForActivePreview()
        {
            if (actionBarView == null)
            {
                return;
            }

            var canConfirm = activeMode == DecorationModeKind.WallDecor
                ? wallMountedSession?.ActivePreview?.CanConfirm == true
                : surfaceSession?.ActivePreview?.HasChanges == true;
            var existing = activeMode == DecorationModeKind.WallDecor
                && wallMountedSession?.ActivePreview?.IsExisting == true;
            var feedback = PlacementFeedbackKey.None;
            if (activeMode == DecorationModeKind.WallDecor
                && wallMountedSession?.ActivePreview is { } wallPreview
                && !wallPreview.IsValid)
            {
                feedback = PlacementFeedbackMapper.Map(
                    WallPlacementResult.Failure(wallPreview.FailureReason));
            }
            AttachActionBarForActiveMode();
            actionBarView.SetModeActions(activeMode, existing);
            if (activeMode == DecorationModeKind.Floor)
            {
                actionBarView.SetFloorUtilityActionsEnabled(
                    surfaceSession?.ActivePreview?.Scope == SurfaceEditScope.SingleGridFloor);
            }
            actionBarView.Show(existing, canConfirm, feedback);
            var keepSurfaceCatalogueExpanded = activeMode == DecorationModeKind.Floor
                || activeMode == DecorationModeKind.Wall;
            if (keepSurfaceCatalogueExpanded)
            {
                catalogueView?.ShowCatalogue();
                catalogueView?.SetSheetState(
                    DecorationSheetState.Expanded,
                    hasActivePreview: true);
            }
            else
            {
                catalogueView?.ShowCollapsedHandle();
                catalogueView?.SetSheetState(
                    DecorationSheetState.CompactPreview,
                    hasActivePreview: true);
            }
            RefreshEditingFeedback();
            UpdateActionPresentation();
        }

        private void RefreshTargetSelectionInstruction()
        {
            if (actionBarView == null || HasAnyActivePreview())
            {
                return;
            }

            AttachActionBarForActiveMode();
            if (activeMode == DecorationModeKind.Wall
                && string.IsNullOrEmpty(selectedWallTarget))
            {
                actionBarView.ShowInstruction(PlacementFeedbackKey.SelectWallTarget);
                return;
            }

            if (activeMode == DecorationModeKind.Floor
                && floorRange == SurfaceEditScope.SingleGridFloor
                && !selectedFloorTarget.HasValue)
            {
                actionBarView.ShowInstruction(PlacementFeedbackKey.SelectFloorGridTarget);
                return;
            }

            actionBarView.Hide();
        }

        private void AttachActionBarForActiveMode()
        {
            if (actionBarView == null)
            {
                return;
            }

            var surfaceHost = catalogueView?.SurfaceFooterHost;
            if (nonSurfaceActionHost == null
                && actionBarView.transform.parent is RectTransform currentHost
                && currentHost != surfaceHost)
            {
                nonSurfaceActionHost = currentHost;
            }

            var isSurfaceMode = (activeMode == DecorationModeKind.Floor
                || activeMode == DecorationModeKind.Wall) && HasAnyActivePreview();
            var targetHost = isSurfaceMode ? surfaceHost : nonSurfaceActionHost;
            if (targetHost != null)
            {
                actionBarView.AttachToHost(targetHost);
            }
            if (p8rAppearance != null && timeControlPanel != null)
                actionBarView.ConfigureInstructionPresentation(timeControlPanel.transform.parent as RectTransform,
                    (RectTransform)timeControlPanel.transform, validationMessageView);
        }

        private void BindCatalogueForActiveMode()
        {
            if (catalogueView == null || phase7CatalogueCategories == null)
            {
                return;
            }

            if (activeMode == DecorationModeKind.Furniture)
            {
                var furnitureRows = phase7CatalogueCategories
                    .Where(category => category != null
                        && (category.CategoryId == "furniture"
                            || category.CategoryId == "cash-register"
                            || category.CategoryId == "coffee-machine"))
                    .Select(category => new DecorationCategoryModel(
                        category.CategoryId,
                        category.DisplayName,
                        category.Items.Where(item =>
                            item.Kind == DecorationCatalogueItemKind.Furniture
                            || item.Kind == DecorationCatalogueItemKind.CashRegister
                            || item.Kind == DecorationCatalogueItemKind.CoffeeMachine)
                            .ToArray()))
                    .ToArray();
                catalogueView.BindCategories(
                    activeMode.ToString(),
                    furnitureRows,
                    item => TrySelectCatalogueItem(item));
                RefreshSurfaceCatalogueState();
                return;
            }

            var expectedKind = activeMode switch
            {
                DecorationModeKind.Floor => DecorationCatalogueItemKind.Floor,
                DecorationModeKind.Wall => DecorationCatalogueItemKind.WallSurface,
                DecorationModeKind.WallDecor => DecorationCatalogueItemKind.WallMounted,
                _ => DecorationCatalogueItemKind.Furniture
            };
            var filtered = phase7CatalogueCategories
                .Where(category => category != null
                    && category.Items.Any(item => item.Kind == expectedKind))
                .Select(category => new DecorationCategoryModel(
                    category.CategoryId,
                    category.DisplayName,
                    category.Items.Where(item => item.Kind == expectedKind).ToArray()))
                .ToArray();
            catalogueView.BindCategories(activeMode.ToString(), filtered, item => TrySelectCatalogueItem(item));
            RefreshSurfaceCatalogueState();
        }

        private void RefreshSurfaceCatalogueState()
        {
            if (catalogueView == null) return;
            if (activeMode == DecorationModeKind.Furniture)
            {
                // Furniture is repeatable content, not an exclusive current style.
                // 家具与设备可重复添加，只标记正在预览的卡片，不显示 Using 勾选。
                catalogueView.SetSurfaceState(null,
                    session?.ActivePreview?.DefinitionId ?? functionalSurfaceSession?.ActivePreview?.DefinitionId);
                return;
            }
            if (activeMode == DecorationModeKind.WallDecor && phase7WallMountedLayout != null)
            {
                catalogueView.SetSurfaceStates(phase7WallMountedLayout.CaptureSnapshot().Instances.Select(item => item.DefinitionId),
                    wallMountedSession?.ActivePreview?.DefinitionId);
                return;
            }
            var preview = surfaceSession?.ActivePreview;
            if (preview != null)
            {
                if (preview.Scope == SurfaceEditScope.Wall)
                    SetWallSurfacePreviewStates(preview);
                else
                    catalogueView.SetSurfaceState(
                        preview.Scope == SurfaceEditScope.WholeRoomFloor ? null : preview.UsingStyleId,
                        preview.PreviewStyleId);
                return;
            }
            if (activeMode == DecorationModeKind.Wall
                && !string.IsNullOrEmpty(selectedWallTarget))
            {
                catalogueView.SetSurfaceStates(
                    GetConfirmedWallStyleIds(selectedWallTarget), null);
                return;
            }
            if (activeMode == DecorationModeKind.Floor
                && floorRange == SurfaceEditScope.SingleGridFloor
                && selectedFloorTarget.HasValue
                && phase7RoomSurfaceLayout != null
                && phase7RoomSurfaceLayout.TryGetFloor(selectedFloorTarget.Value, out var floor))
            {
                catalogueView.SetSurfaceState(floor.StyleId, null);
                return;
            }
            catalogueView.SetSurfaceState(null, null);
        }

        private IReadOnlyList<string> GetConfirmedWallStyleIds(string surfaceId)
        {
            if (phase7RoomSurfaceLayout == null
                || string.IsNullOrEmpty(surfaceId)
                || !phase7RoomSurfaceLayout.TryGetWall(surfaceId, out var wall))
                return Array.Empty<string>();

            var usingIds = new List<string>(2) { wall.BaseStyleId };
            var wainscotingId = wall.WainscotingStyleId;
            if (string.IsNullOrEmpty(wainscotingId))
            {
                wainscotingId = phase7StylesById.Values
                    .FirstOrDefault(style => style != null
                        && style.Kind == SurfaceStyleKind.Wainscoting
                        && style.IsNoneOption)
                    ?.StyleId;
            }
            if (!string.IsNullOrEmpty(wainscotingId))
                usingIds.Add(wainscotingId);
            return usingIds;
        }

        private void SetWallSurfacePreviewStates(SurfacePreviewTransaction preview)
        {
            if (catalogueView == null)
            {
                return;
            }

            var usingIds = new HashSet<string>(
                GetConfirmedWallStyleIds(preview.TargetWallSurfaceId),
                StringComparer.Ordinal);
            var previewIds = new HashSet<string>(StringComparer.Ordinal);
            if (!string.IsNullOrEmpty(preview.PreviewWallBaseStyleId))
            {
                previewIds.Add(preview.PreviewWallBaseStyleId);
            }
            if (!string.IsNullOrEmpty(preview.PreviewWallWainscotingStyleId))
            {
                previewIds.Add(preview.PreviewWallWainscotingStyleId);
            }

            catalogueView.SetSurfaceStates(usingIds, null);
            foreach (var tile in catalogueView
                         .GetComponentsInChildren<DecorationCatalogueTileView>(true))
            {
                tile.SetSurfaceState(
                    usingIds.Contains(tile.ItemId),
                    previewIds.Contains(tile.ItemId));
            }
        }

        private void ShowActionForResult(PlacementResult result)
        {
            var preview = session.ActivePreview;
            if (preview == null)
            {
                return;
            }

            var existingSourceStillPresent = !preview.IsNew
                && layoutRuntime.Layout.TryGetFurnitureInstance(
                    preview.SourceInstanceId,
                    out _);
            AttachActionBarForActiveMode();
            actionBarView.SetModeActions(activeMode, existingSourceStillPresent);
            actionBarView.Show(
                existingSourceStillPresent,
                result.Succeeded,
                PlacementFeedbackMapper.Map(result));
            RefreshEditingFeedback(result);
            UpdateActionPresentation();
        }

        private void UpdateActionPresentation()
        {
            if (actionBarView == null || !actionBarView.IsVisible)
            {
                return;
            }

            Bounds bounds;
            var hasAttachedPickUpSign = false;
            var hasWallDecorPreview = false;
            var hasCashRegisterPreview = false;
            DecorationActionPresentation presentation;
            if (functionalSurfaceSession?.ActivePreview is { } functionalPreview)
            {
                if (!TryGetFunctionalSurfacePreviewBounds(functionalPreview.Kind, out bounds))
                {
                    return;
                }
                presentation = functionalPreview.IsNew
                    ? DecorationActionPresentation.New
                    : DecorationActionPresentation.Existing;
                hasAttachedPickUpSign = functionalPreview.Kind == FunctionalSurfacePreviewKind.PickUpPoint;
                hasCashRegisterPreview = functionalPreview.Kind == FunctionalSurfacePreviewKind.MountedEquipment
                    && ResolveMountedCatalogueKind(functionalPreview.DefinitionId) == DecorationCatalogueItemKind.CashRegister;
            }
            else if (activeMode == DecorationModeKind.WallDecor
                && wallMountedSession?.ActivePreview is { } wallPreview)
            {
                if (!TryGetWallMountedPreviewBounds(out bounds))
                {
                    return;
                }
                presentation = wallPreview.IsExisting
                    ? DecorationActionPresentation.Existing
                    : DecorationActionPresentation.New;
                hasWallDecorPreview = true;
            }
            else
            {
                var preview = session?.ActivePreview;
                if (preview == null || !previewView.TryGetWorldBounds(out bounds))
                {
                    return;
                }
                // A pickup sign follows its support but is not parented to the furniture mesh.
                // 操作栏也避开柜台上的取餐牌；不改变按钮尺寸、间距或点击区域。
                if (!preview.IsNew && pickUpPointIndicatorView != null && layoutRuntime?.FunctionalSurfaceLayout != null)
                {
                    foreach (var point in layoutRuntime.FunctionalSurfaceLayout.PickUpPoints)
                    {
                        if (point.Address.SupportFurnitureInstanceId != preview.SourceInstanceId
                            || !pickUpPointIndicatorView.TryGet(point.InstanceId, out var indicator)) continue;
                        foreach (var renderer in indicator.GetComponentsInChildren<Renderer>(true))
                        {
                            if (!renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                            bounds.Encapsulate(GetStablePresentationBounds(renderer));
                            hasAttachedPickUpSign = true;
                        }
                    }
                }
                presentation = preview.IsNew
                    ? DecorationActionPresentation.New
                    : DecorationActionPresentation.Existing;
            }

            var preferred = GetActionPresentationPreferredPoint(bounds);
            if (preferred.x == float.MinValue)
            {
                return;
            }

            if (hasAttachedPickUpSign || hasWallDecorPreview)
            {
                // Presentation is centered on its anchor: also reserve half the actual screen-space target height.
                // 操作栏按中心定位；预留完整点击区，不能遮挡取餐牌或小墙饰。
                var halfHeight = 0f;
                foreach (var button in actionBarView.GetComponentsInChildren<Button>())
                    if (TryGetScreenRect((RectTransform)button.transform, out var buttonRect))
                        halfHeight = Mathf.Max(halfHeight, buttonRect.height * .5f);
                preferred.y += halfHeight;
            }

            var safeArea = GetActionPresentationSafeArea();
            Rect? avoidWorldRect = null;
            if (p8rAppearance != null && (hasAttachedPickUpSign || hasWallDecorPreview || hasCashRegisterPreview))
            {
                var minimum = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
                var maximum = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
                for (var index = 0; index < 8; index++)
                {
                    var corner = new Vector3((index & 1) == 0 ? bounds.min.x : bounds.max.x,
                        (index & 2) == 0 ? bounds.min.y : bounds.max.y, (index & 4) == 0 ? bounds.min.z : bounds.max.z);
                    var projected = targetCamera.WorldToScreenPoint(corner);
                    if (projected.z < 0) continue;
                    minimum = Vector2.Min(minimum, projected); maximum = Vector2.Max(maximum, projected);
                }
                if (minimum.x <= maximum.x && minimum.y <= maximum.y)
                    avoidWorldRect = Rect.MinMaxRect(minimum.x, minimum.y, maximum.x, maximum.y);
            }
            if (hasCashRegisterPreview && cashRegisterSideIndicators != null
                && cashRegisterSideIndicators.TryGetPresentationBounds(out var roleBounds))
            {
                // CR-only obstacle includes both icons and their complete animation envelope.
                // 沿用操作栏现有避让，不改变 pickup sign、wall decor 或按钮点击区域。
                var worldRect = avoidWorldRect ?? roleBounds;
                avoidWorldRect = Rect.MinMaxRect(Mathf.Min(worldRect.xMin, roleBounds.xMin),
                    Mathf.Min(worldRect.yMin, roleBounds.yMin), Mathf.Max(worldRect.xMax, roleBounds.xMax),
                    Mathf.Max(worldRect.yMax, roleBounds.yMax));
            }
            actionBarView.SetPresentation(
                presentation,
                preferred,
                safeArea,
                avoidWorldRect, GetReadinessPresentationObstacle());
        }

        private void RebindReadinessPresentation(ValidationMessageView view)
        {
            if (p8rAppearance != null && view != null && timeControlPanel != null)
                view.ConfigureP8RHud((RectTransform)timeControlPanel.transform);
            if (subscribedReadinessView == view) return;
            if (subscribedReadinessView != null) subscribedReadinessView.DetailsVisibilityChanged -= HandleP8RReadinessPresentationChanged;
            subscribedReadinessView = view;
            if (subscribedReadinessView != null) subscribedReadinessView.DetailsVisibilityChanged += HandleP8RReadinessPresentationChanged;
        }

        private void HandleP8RReadinessPresentationChanged()
        {
            if (p8rAppearance == null) return;
            catalogueView?.SetTopObstruction(validationMessageView != null && validationMessageView.IsVisible
                ? (RectTransform)validationMessageView.transform : null);
            actionBarView?.RefreshInstructionLayout();
            UpdateActionPresentation();
        }

        private void HandleInstructionPresentationChanged()
        {
            if (p8rAppearance != null) catalogueView?.SetInstructionObstruction(actionBarView.VisibleInstructionRect);
        }

        private bool TryGetFunctionalSurfacePreviewBounds(
            FunctionalSurfacePreviewKind kind,
            out Bounds bounds)
        {
            var previewObject = kind == FunctionalSurfacePreviewKind.MountedEquipment
                ? surfaceMountedPreviewView?.CurrentGhost
                : pickUpPointIndicatorView?.CurrentPreview;
            var renderers = previewObject != null
                ? previewObject.GetComponentsInChildren<Renderer>(true)
                    .Where(item => item.enabled && item.gameObject.activeInHierarchy)
                    .ToArray()
                : Array.Empty<Renderer>();
            if (renderers.Length == 0)
            {
                bounds = default;
                return false;
            }

            bounds = GetStablePresentationBounds(renderers[0]);
            for (var index = 1; index < renderers.Length; index++)
            {
                bounds.Encapsulate(GetStablePresentationBounds(renderers[index]));
            }
            return true;
        }

        private static Bounds GetStablePresentationBounds(Renderer renderer)
        {
            var sign = renderer.GetComponent<AnimalCafe.UI.P8R.P8RPickUpSignBillboard>();
            return sign != null ? sign.GetPresentationBounds(renderer) : renderer.bounds;
        }

        private bool TryGetWallMountedPreviewBounds(out Bounds bounds)
        {
            var ghost = wallMountedProjectionView?.CurrentGhost;
            var renderers = ghost != null
                ? ghost.GetComponentsInChildren<Renderer>(true)
                    .Where(item => item.enabled && item.gameObject.activeInHierarchy)
                    .ToArray()
                : Array.Empty<Renderer>();
            if (renderers.Length == 0)
            {
                bounds = default;
                return false;
            }

            bounds = renderers[0].bounds;
            for (var index = 1; index < renderers.Length; index++)
            {
                bounds.Encapsulate(renderers[index].bounds);
            }
            return true;
        }

        private Vector2 GetActionPresentationPreferredPoint(Bounds bounds)
        {
            var preferred = new Vector2(float.MinValue, float.MinValue);
            for (var index = 0; index < 8; index++)
            {
                var corner = new Vector3(
                    (index & 1) == 0 ? bounds.min.x : bounds.max.x,
                    (index & 2) == 0 ? bounds.min.y : bounds.max.y,
                    (index & 4) == 0 ? bounds.min.z : bounds.max.z);
                var screen = targetCamera.WorldToScreenPoint(corner);
                if (screen.z < 0f)
                {
                    continue;
                }

                preferred.x = Mathf.Max(preferred.x, screen.x);
                preferred.y = Mathf.Max(preferred.y, screen.y);
            }

            if (preferred.x == float.MinValue)
            {
                return preferred;
            }

            return preferred + new Vector2(8f, 8f);
        }

        private Rect? GetReadinessPresentationObstacle()
        {
            return p8rAppearance != null && validationMessageView != null && validationMessageView.IsVisible
                && TryGetScreenRect((RectTransform)validationMessageView.transform, out var rect) ? rect : (Rect?)null;
        }

        private Rect GetActionPresentationSafeArea()
        {
            var safeArea = Screen.safeArea;
            if (safeArea.width <= 0f || safeArea.height <= 0f)
            {
                safeArea = targetCamera.pixelRect;
            }

            if (p8rAppearance != null && timeControlPanel != null
                && timeControlPanel.transform.parent is RectTransform safeHost
                && TryGetScreenRect(safeHost, out var hostRect))
                safeArea = Rect.MinMaxRect(Mathf.Max(safeArea.xMin, hostRect.xMin), Mathf.Max(safeArea.yMin, hostRect.yMin),
                    Mathf.Min(safeArea.xMax, hostRect.xMax), Mathf.Min(safeArea.yMax, hostRect.yMax));

            var rail = decorationModeButton != null
                ? decorationModeButton.transform.parent as RectTransform
                : null;
            if (rail != null
                && rail.gameObject.activeInHierarchy
                && TryGetScreenRect(rail, out var railRect))
            {
                if (p8rAppearance != null)
                {
                    // P8R HUD spans the top safe area; it is no longer a vertical right rail.
                    // 新HUD横向排列，只预留顶部高度，不再把可放置UI宽度夹成零。
                    safeArea.yMax = Mathf.Max(safeArea.yMin, Mathf.Min(safeArea.yMax, railRect.yMin - 8f));
                }
                else safeArea.xMax = Mathf.Max(
                    safeArea.xMin,
                    Mathf.Min(safeArea.xMax, railRect.xMin - 16f));
            }

            if (catalogueView != null
                && catalogueView.State == DecorationCatalogueState.Collapsed
                && catalogueView.CollapsedHandleRect != null
                && catalogueView.CollapsedHandleRect.gameObject.activeInHierarchy
                && TryGetScreenRect(catalogueView.CollapsedHandleRect, out var handleRect))
            {
                ExcludeVerticalObstacle(ref safeArea, handleRect, preferUpperRegion: true);
            }

            if (p8rAppearance != null && catalogueView != null && catalogueView.IsCollapsed
                && modeTabsView != null && modeTabsView.gameObject.activeInHierarchy
                && TryGetScreenRect((RectTransform)modeTabsView.transform, out var tabsRect))
                ExcludeVerticalObstacle(ref safeArea, tabsRect, preferUpperRegion: true);

            if (storeModalView != null
                && storeModalView.IsOpen
                && storeModalView.ContentRect != null
                && storeModalView.ContentRect.gameObject.activeInHierarchy
                && TryGetScreenRect(storeModalView.ContentRect, out var modalRect))
            {
                var lowerHeight = Mathf.Max(0f, modalRect.yMin - 16f - safeArea.yMin);
                var upperHeight = Mathf.Max(0f, safeArea.yMax - modalRect.yMax - 16f);
                ExcludeVerticalObstacle(
                    ref safeArea,
                    modalRect,
                    preferUpperRegion: upperHeight >= lowerHeight);
            }
            return safeArea;
        }

        private bool TryGetScreenRect(RectTransform rect, out Rect screenRect)
        {
            var canvas = rect != null ? rect.GetComponentInParent<Canvas>() : null;
            var eventCamera = canvas != null
                && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.rootCanvas.worldCamera ?? targetCamera
                : null;
            if (rect == null)
            {
                screenRect = default;
                return false;
            }

            rect.GetWorldCorners(actionPresentationCorners);
            var minimum = RectTransformUtility.WorldToScreenPoint(
                eventCamera, actionPresentationCorners[0]);
            var maximum = minimum;
            for (var index = 1; index < actionPresentationCorners.Length; index++)
            {
                var point = RectTransformUtility.WorldToScreenPoint(
                    eventCamera, actionPresentationCorners[index]);
                minimum = Vector2.Min(minimum, point);
                maximum = Vector2.Max(maximum, point);
            }

            screenRect = Rect.MinMaxRect(minimum.x, minimum.y, maximum.x, maximum.y);
            return !float.IsNaN(screenRect.xMin)
                && !float.IsNaN(screenRect.yMin)
                && !float.IsInfinity(screenRect.xMin)
                && !float.IsInfinity(screenRect.yMin);
        }

        private static void ExcludeVerticalObstacle(
            ref Rect safeArea,
            Rect obstacle,
            bool preferUpperRegion)
        {
            if (!safeArea.Overlaps(obstacle))
            {
                return;
            }

            if (preferUpperRegion)
            {
                safeArea.yMin = Mathf.Min(
                    safeArea.yMax,
                    Mathf.Max(safeArea.yMin, obstacle.yMax + 16f));
            }
            else
            {
                safeArea.yMax = Mathf.Max(
                    safeArea.yMin,
                    Mathf.Min(safeArea.yMax, obstacle.yMin - 16f));
            }
        }

        private void SyncActivePreviewPresentation()
        {
            var preview = session?.ActivePreview;
            if (preview == null)
            {
                ClearPreviewPresentation();
                return;
            }

            var cells = layoutRuntime.Layout.GetFurnitureFootprintCells(
                preview.DefinitionId,
                preview.ProposedPosition,
                preview.ProposedRotation);
            if (!string.Equals(
                previewDefinitionId,
                preview.DefinitionId,
                StringComparison.Ordinal))
            {
                if (!contentCatalog.TryGetPrefab(preview.DefinitionId, out var prefab)
                    || prefab == null)
                {
                    throw new InvalidOperationException(
                        $"Furniture Definition '{preview.DefinitionId}' has no shared Prefab.");
                }

                previewView.Show(prefab, cells);
                previewDefinitionId = preview.DefinitionId;
            }

            previewView.SetPlacement(
                cells,
                preview.ProposedRotation,
                sanitizedFurnitureHoverHeight);
            ProjectFunctionalSurfaceContentToPreview(preview);
            var placementAllowed = preview.PlacementResult.Succeeded &&
                (navigationBridge == null || navigationBridge.CanPreviewFurniture(preview));
            previewView.SetValidity(placementAllowed);
            gridView.ShowFootprint(cells, placementAllowed);
        }

        private void ProjectFunctionalSurfaceContentToPreview(
            FurniturePlacementPreview preview)
        {
            if (preview.IsNew
                || previewView.CurrentPreviewTransform == null)
            {
                return;
            }

            surfaceMountedSceneRegistry?.ProjectSupportPreview(
                preview.SourceInstanceId,
                previewView.CurrentPreviewTransform);
            pickUpPointIndicatorView?.ProjectSupportPreview(
                preview.SourceInstanceId,
                previewView.CurrentPreviewTransform);
        }

        private void ClearPreviewPresentation()
        {
            if (previewView != null)
            {
                previewView.Hide();
            }
            if (gridView != null)
            {
                gridView.ClearFootprint();
            }
            previewDefinitionId = null;
        }

        private void RouteTouchResult(DecorationTouchRoutingResult result)
        {
            if (result.Owner == DecorationGestureOwner.Pinch)
            {
                furnitureDragScreenPositionInitialized = false;
                cameraDriver.StopEdgeAutoPan();
                if (result.PinchZoomRequested)
                {
                    cameraDriver.ApplyPinchZoom(result.PinchDistanceDelta);
                }

                return;
            }

            if (result.FurnitureDragRequested)
            {
                var rawFinger = result.FurnitureDragScreenPosition
                    - Vector2.up * sanitizedFurnitureDragOffsetPixels;
                var pointerMoved = !furnitureDragScreenPositionInitialized
                    || rawFinger != lastFurnitureDragScreenPosition;
                lastFurnitureDragScreenPosition = rawFinger;
                furnitureDragScreenPositionInitialized = true;
                var excluded = storeModalView.IsOpen || IsUiAt(rawFinger);
                cameraDriver.ApplyFurnitureEdgeAutoPan(
                    result.Owner,
                    touchRouter.IsDragging,
                    rawFinger,
                    targetCamera.pixelRect,
                    Screen.safeArea,
                    excluded);

                if (pointerMoved
                    && !excluded
                    && TryProjectScreenToGrid(
                        result.FurnitureDragScreenPosition,
                        out var position))
                {
                    ApplyPreviewMove(position);
                }

                return;
            }

            furnitureDragScreenPositionInitialized = false;
            cameraDriver.StopEdgeAutoPan();
            if (result.CameraPanRequested)
            {
                cameraDriver.ApplyScenePan(result.CameraPanDelta);
            }

            if (result.TapReleased
                && result.OriginHit.Kind == DecorationTouchHitKind.Scene
                && session.ActivePreview == null)
            {
                sceneInteraction.ClearSelection();
            }
        }

        private void HandleFurnitureFrame(DecorationTouchRoutingResult result)
        {
            if (functionalSurfaceSession?.ActivePreview == null)
            {
                RouteTouchResult(result);
                return;
            }

            if (result.GestureCanceled)
            {
                CancelFunctionalSurfacePreview();
                catalogueView?.ShowCatalogue();
                return;
            }

            if (result.FunctionalSurfaceDragRequested)
            {
                // UI or an unprojectable frame is not a floor drop; retain the last pose.
                // 拖过按钮或暂时没有场景落点时保持原位，不清空桌面绑定。
                if (result.CurrentHit.Kind == DecorationTouchHitKind.Ui
                    || (!result.CurrentHit.FunctionalSurfaceAddress.HasValue
                        && !result.CurrentHit.FloorPosition.HasValue))
                {
                    return;
                }
                if (!result.CurrentHit.FunctionalSurfaceAddress.HasValue)
                {
                    if (result.CurrentHit.FloorPosition.HasValue)
                        mountedPreviewFloorPosition = ClampFunctionalPreviewFloorPosition(
                            result.CurrentHit.FloorPosition.Value);
                }
                TryMoveFunctionalSurfacePreview(
                    result.CurrentHit.FunctionalSurfaceAddress ?? default);
                return;
            }

            if (result.CameraPanRequested)
            {
                cameraDriver?.ApplyScenePan(result.CameraPanDelta);
            }
        }

        private void HandleFloorFrame(DecorationTouchRoutingResult result)
        {
            if (result.TapReleased)
            {
                TryHandleSceneTap(result.OriginHit);
                return;
            }
            if (result.CameraPanRequested)
            {
                cameraDriver.ApplyScenePan(result.CameraPanDelta);
            }
        }

        private void HandleWallFrame(DecorationTouchRoutingResult result)
        {
            if (result.TapReleased)
            {
                TryHandleSceneTap(result.OriginHit);
                return;
            }
            if (result.CameraPanRequested)
            {
                cameraDriver.ApplyScenePan(result.CameraPanDelta);
            }
        }

        private void HandleWallMountedFrame(DecorationTouchRoutingResult result)
        {
            if (result.TapReleased)
            {
                TryHandleSceneTap(result.OriginHit);
                return;
            }
            if (result.SceneDragRequested)
            {
                TryHandleSceneDrag(result.CurrentHit);
                return;
            }
            if (result.CameraPanRequested)
            {
                cameraDriver.ApplyScenePan(result.CameraPanDelta);
            }
        }

        // A floor-hovering station occupies one cell; stop at the nearest floor cell.
        // 设备离开桌面后只限制悬浮位置，仍须放回有效桌面 Slot 才能确认。
        private GridPosition ClampFunctionalPreviewFloorPosition(GridPosition position)
        {
            var bounds = gridSpace.Bounds;
            // Non-visual sessions can exist before grid presentation is configured.
            if (bounds.Size.Width <= 0 || bounds.Size.Height <= 0) return position;
            return new GridPosition(
                Math.Clamp(position.X, bounds.Origin.X, checked(bounds.Origin.X + bounds.Size.Width - 1)),
                Math.Clamp(position.Y, bounds.Origin.Y, checked(bounds.Origin.Y + bounds.Size.Height - 1)));
        }

        private void ShowFunctionalSurfacePreviewChrome()
        {
            catalogueView?.ShowCollapsedHandle();
            catalogueView?.SetSheetState(
                DecorationSheetState.CompactPreview,
                hasActivePreview: true);
        }

        private void RefreshFunctionalSurfacePreviewViews()
        {
            var preview = functionalSurfaceSession?.ActivePreview;
            if (preview == null)
            {
                cashRegisterSideIndicators?.Hide();
                return;
            }

            HideFunctionalSurfaceSource(preview);
            surfaceMountedPreviewView?.Hide();
            pickUpPointIndicatorView?.HidePreview();
            Pose? floorPose = null;
            if (gridRoot != null && gridSpace.Settings != null)
            {
                // A catalogue selection without any Counter starts over the visible grid.
                // 尚无 Counter 时也显示地面 Preview，玩家仍可 Cancel 或拖回 Slot。
                if (!mountedPreviewFloorPosition.HasValue
                    && !FunctionalSurfaceViewPositioning.TryResolveSlot(
                        preview.Address, sceneRegistry, out _, out _)
                    && targetCamera != null
                    && TryProjectScreenToGrid(targetCamera.pixelRect.center, out var initialCell))
                {
                    mountedPreviewFloorPosition = ClampFunctionalPreviewFloorPosition(initialCell);
                }
                if (mountedPreviewFloorPosition.HasValue)
                {
                    floorPose = new Pose(
                        gridRoot.TransformPoint(gridSpace.GetCellCenterLocal(
                            mountedPreviewFloorPosition.Value)),
                        gridRoot.rotation);
                }
            }
            var hoverOffset = (gridRoot != null ? gridRoot.up : Vector3.up)
                * sanitizedFurnitureHoverHeight;
            if (preview.Kind == FunctionalSurfacePreviewKind.MountedEquipment)
            {
                var placementAllowed = preview.CanConfirm &&
                    (navigationBridge == null || navigationBridge.CanPreviewMounted(preview));
                surfaceMountedPreviewView?.Show(preview, hoverOffset, floorPose, placementAllowed);
            }
            else
            {
                pickUpPointIndicatorView?.ShowPreview(preview, hoverOffset, floorPose);
            }

            if (actionBarView == null)
            {
                return;
            }

            var kind = preview.Kind == FunctionalSurfacePreviewKind.PickUpPoint
                ? DecorationCatalogueItemKind.PickUpPoint
                : ResolveMountedCatalogueKind(preview.DefinitionId);
            AttachActionBarForActiveMode();
            actionBarView.SetCatalogueItemActions(kind, !preview.IsNew);
            actionBarView.Show(
                canStore: !preview.IsNew,
                canConfirm: preview.CanConfirm,
                feedback: PlacementFeedbackMapper.Map(preview.Validation));
            RefreshEditingFeedback();
            RefreshCashRegisterSideIndicators(kind);
            UpdateActionPresentation();
        }

        private void HandleCashRegisterPresentationChanged()
        {
            if (isActiveAndEnabled && isOpen) UpdateActionPresentation();
        }

        private void RefreshCashRegisterSideIndicators(DecorationCatalogueItemKind kind)
        {
            var ghost = surfaceMountedPreviewView != null ? surfaceMountedPreviewView.CurrentGhost : null;
            if (!isOpen || p8rAppearance == null || kind != DecorationCatalogueItemKind.CashRegister
                || ghost == null || nonSurfaceActionHost == null)
            {
                cashRegisterSideIndicators?.Hide();
                return;
            }
            if (cashRegisterSideIndicators == null)
            {
                var root = new GameObject("CashRegisterSideIndicators", typeof(RectTransform));
                root.transform.SetParent(nonSurfaceActionHost, false);
                // Floating role icons stay behind the existing action buttons.
                // 悬浮角色图标不覆盖操作按钮；箭头单独绘制在地面。
                root.transform.SetSiblingIndex(actionBarView.transform.GetSiblingIndex());
                cashRegisterSideIndicators = root.AddComponent<CashRegisterSideIndicatorView>();
                cashRegisterSideIndicators.Configure(p8rAppearance, targetCamera, GetActionPresentationSafeArea,
                    actionBarView.transform.Find("ActionPanel") as RectTransform,
                    functionalSurfacePreviewPrefab != null
                        ? functionalSurfacePreviewPrefab.transform.Find("Footprint")?.GetComponent<Renderer>()?.sharedMaterial : null,
                    gridRoot, gridSpace, GetReadinessPresentationObstacle);
                cashRegisterSideIndicators.PresentationChanged += HandleCashRegisterPresentationChanged;
            }
            var preview = functionalSurfaceSession.ActivePreview;
            var anchors = layoutRuntime.ResolveCashRegisterPreviewAnchors(preview);
            cashRegisterSideIndicators.SetCovered(EditingModalOwnsInput()
                || catalogueView != null && catalogueView.SheetState == DecorationSheetState.Expanded);
            cashRegisterSideIndicators.Show(ghost, anchors,
                CashRegisterRoleInvalid(anchors, InteractionRole.Employee),
                CashRegisterRoleInvalid(anchors, InteractionRole.Customer));
        }

        // Surface-slot validation is separate: an occupied desktop does not block both floor roles.
        // 桌面占用由原 placement feedback 说明，不把它误报成双侧站位受阻。
        private bool CashRegisterRoleInvalid(ResolvedStationAnchors anchors, InteractionRole role) =>
            !anchors.TryGetAnchor(role, out var anchor)
            || LayoutReadinessEvaluator.GetAnchorObstruction(layoutRuntime.Layout, anchor.Position).HasValue;

        private void RebuildConfirmedFunctionalSurfaceViews()
        {
            cashRegisterSideIndicators?.Hide();
            mountedPreviewFloorPosition = null;
            surfaceMountedPreviewView?.Hide();
            pickUpPointIndicatorView?.HidePreview();
            var layout = layoutRuntime?.FunctionalSurfaceLayout;
            if (layout != null)
            {
                surfaceMountedSceneRegistry?.Rebuild(layout.MountedInstances);
                pickUpPointIndicatorView?.Rebuild(layout.PickUpPoints, isOpen);
            }
            hiddenFunctionalSurfaceSourceInstanceId = null;
            ClearEditingFeedbackIfPreviewEnded();
            if (!hasPublishedReadinessFeedback)
            {
                validationMessageView?.Clear();
            }
            actionBarView?.Hide();
        }

        private void ShowNavigationRejection(string reason)
        {
            currentEditingMessage=reason; currentEditingInvalid=true;
            PresentCurrentEditingFeedback();
        }
        private void PublishConfirmedLayoutMutation()
        {
            MarkConfirmedLayoutChange();
            RebuildConfirmedFunctionalSurfaceViews();
            if (layoutRuntime?.CurrentReadiness != null
                && layoutRuntime.FunctionalSurfaceLayout != null)
            {
                layoutRuntime.RecalculateReadiness();
                RefreshInteractionAnchorDebugView();
                PublishCurrentReadinessFeedback();
            }
            if (navigationBridge != null) navigationBridge.ConfirmedLayoutChanged();
        }

        private void MarkConfirmedLayoutChange()
        { if (isOpen) hasConfirmedLayoutChanges = true; }

        private void RefreshInteractionAnchorDebugView()
        {
            if (interactionAnchorDebugView == null
                || layoutRuntime?.CurrentReadiness == null)
            {
                return;
            }

            interactionAnchorDebugView.Rebuild(
                layoutRuntime.CurrentReadiness,
                interactionAnchorDebugVisible);
        }

        private void PublishCurrentReadinessFeedback()
        {
            var readiness = layoutRuntime?.CurrentReadiness;
            if (readiness == null || validationMessageView == null)
            {
                return;
            }

            validationMessageView.SetDecorationMode(isOpen);
            validationMessageView.ShowReadiness(readiness);
            validationMessageView.SetPreviewPending(HasAnyActivePreview());
            hasPublishedReadinessFeedback = true;
        }

        private void HideFunctionalSurfaceSource(FunctionalSurfacePlacementPreview preview)
        {
            if (preview.IsNew)
            {
                return;
            }

            hiddenFunctionalSurfaceSourceInstanceId = preview.InstanceId;
            if (preview.Kind == FunctionalSurfacePreviewKind.MountedEquipment)
            {
                if (surfaceMountedSceneRegistry != null
                    && surfaceMountedSceneRegistry.TryGet(preview.InstanceId, out var mounted))
                {
                    mounted.SetActive(false);
                }
            }
            else if (pickUpPointIndicatorView != null
                && pickUpPointIndicatorView.TryGet(preview.InstanceId, out var pickUp))
            {
                pickUp.SetActive(false);
            }
        }

        private static IReadOnlyList<string> GetFunctionalSurfaceDiagnosticIds(
            FunctionalSurfacePlacementPreview preview)
        {
            return new[]
            {
                preview.InstanceId,
                preview.DefinitionId,
                preview.Address.SupportFurnitureInstanceId,
                preview.Address.SlotId
            }.Where(id => !string.IsNullOrWhiteSpace(id)).ToArray();
        }

        private DecorationCatalogueItemKind ResolveMountedCatalogueKind(string definitionId)
        {
            if (contentCatalog != null
                && contentCatalog.TryGetDefinitionAsset(definitionId, out var definition)
                && definition.FunctionType == FurnitureFunctionType.CoffeeMachine)
            {
                return DecorationCatalogueItemKind.CoffeeMachine;
            }

            return DecorationCatalogueItemKind.CashRegister;
        }

        private string currentEditingMessage;
        private bool currentEditingInvalid;
        public IReadOnlyList<string> EditingDiagnosticIds { get; private set; } = Array.Empty<string>();

        private void RefreshEditingFeedback(PlacementResult furnitureResult = null)
        {
            validationMessageView?.SetPreviewPending(HasAnyActivePreview());
            RefreshSurfaceCatalogueState();
            // Enable the new feedback on the P8 runtime, leaving historical P5/P6 Toasts unchanged.
            if (functionalSurfaceSession == null) return;
            var functional = functionalSurfaceSession.ActivePreview;
            if (functional != null)
            {
                var subject = functional.Kind == FunctionalSurfacePreviewKind.PickUpPoint ? "取餐点"
                    : ResolveMountedCatalogueKind(functional.DefinitionId) == DecorationCatalogueItemKind.CoffeeMachine
                        ? "咖啡机" : "收银机";
                if (p8rAppearance != null)
                {
                    subject = p8rAppearance.Text(functional.Kind == FunctionalSurfacePreviewKind.PickUpPoint ? "catalogue.pickup"
                        : ResolveMountedCatalogueKind(functional.DefinitionId) == DecorationCatalogueItemKind.CoffeeMachine
                            ? "item.coffee_machine" : "item.cash_register");
                    SetEditingFeedback(subject, p8rAppearance.Text(functional.CanConfirm ? "preview.valid"
                        : "functional." + functional.Validation.FailureReason), !functional.CanConfirm,
                        GetFunctionalSurfaceDiagnosticIds(functional));
                    return;
                }
                SetEditingFeedback(subject, functional.CanConfirm ? PlacementFeedbackMapper.ValidEditingPosition
                    : PlacementFeedbackMapper.GetPlayerMessage(functional.Validation), !functional.CanConfirm,
                    GetFunctionalSurfaceDiagnosticIds(functional));
            }
            else if (session?.ActivePreview is { } furniture)
            {
                var result = furnitureResult ?? furniture.PlacementResult;
                if (p8rAppearance != null)
                {
                    SetEditingFeedback(GetEditingFurnitureName(furniture.DefinitionId, "Furniture"),
                        p8rAppearance.Text(result.Succeeded ? "preview.valid" : "placement." + result.FailureReason), !result.Succeeded);
                    return;
                }
                SetEditingFeedback(GetEditingFurnitureName(furniture.DefinitionId, "家具"),
                    result.Succeeded ? PlacementFeedbackMapper.ValidEditingPosition
                        : PlacementFeedbackMapper.GetPlayerMessage(result), !result.Succeeded);
            }
            else if (wallMountedSession?.ActivePreview is { } wall)
            {
                if (p8rAppearance != null)
                {
                    SetEditingFeedback(p8rAppearance.ItemName(wall.DefinitionId, p8rAppearance.Text("nav.wall_decor")),
                        p8rAppearance.Text(wall.IsValid ? "preview.valid" : "wall." + wall.FailureReason), !wall.IsValid);
                    RefreshSurfaceCatalogueState();
                    return;
                }
                SetEditingFeedback(GetEditingFurnitureName(wall.DefinitionId, "墙饰"),
                    PlacementFeedbackMapper.GetPlayerMessage(wall.IsValid ? WallPlacementResult.Success()
                        : WallPlacementResult.Failure(wall.FailureReason)), !wall.IsValid);
            }
            else if (surfaceSession?.ActivePreview is { } surface)
            {
                if (p8rAppearance != null)
                {
                    SetEditingFeedback(p8rAppearance.Text(activeMode == DecorationModeKind.Floor ? "nav.floor" : "nav.wall"),
                        activeMode == DecorationModeKind.Floor ? GetFloorEditingSummary(surface)
                            : p8rAppearance.Text(surface.HasChanges ? "surface.ready" : "surface.choose"), false);
                    return;
                }
                SetEditingFeedback(activeMode == DecorationModeKind.Floor ? "地板" : "墙面",
                    activeMode == DecorationModeKind.Floor ? GetFloorEditingSummary(surface)
                        : surface.HasChanges ? PlacementFeedbackMapper.SurfaceChangesReady
                            : PlacementFeedbackMapper.ChooseSurfaceStyle, false);
            }
            else ClearEditingFeedbackIfPreviewEnded();
        }

        private string GetFloorEditingSummary(SurfacePreviewTransaction preview)
        {
            // Count actual differences, not painted strokes: Undo and a repeated style can restore cells.
            // 统计与已确认地板的实际差异；重复涂抹与撤销不会虚增格数。
            var changed = 0;
            foreach (var tile in preview.ProposedSnapshot.FloorTiles)
            {
                if (phase7RoomSurfaceLayout == null || !phase7RoomSurfaceLayout.TryGetFloor(
                        new GridPosition(tile.X, tile.Y), out var confirmed)
                    || confirmed.StyleId != tile.StyleId || confirmed.Rotation != tile.Rotation) changed++;
            }
            var wholeRoom = preview.Scope == SurfaceEditScope.WholeRoomFloor;
            if (p8rAppearance != null)
            {
                var key = wholeRoom ? "floor.whole_summary" : "floor.grid_summary";
                if (changed == 1) key += "_one";
                return p8rAppearance.Text(key).Replace("{count}", changed.ToString());
            }
            return (wholeRoom ? "整个房间" : "逐格涂抹") + $" · 已改 {changed} 格\n"
                + (wholeRoom ? "取消可放弃本次预览" : "撤销仅影响本次预览");
        }

        private string GetEditingFurnitureName(string definitionId, string fallback)
        {
            if (contentCatalog == null || !contentCatalog.TryGetDefinitionAsset(definitionId, out var asset)) return fallback;
            return p8rAppearance != null && activeMode == DecorationModeKind.Furniture
                ? p8rAppearance.ItemName(asset, asset.DisplayName) : asset.DisplayName;
        }

        private void SetEditingFeedback(string subject, string reason, bool invalid,
            IEnumerable<string> diagnosticIds = null)
        {
            currentEditingMessage = p8rAppearance != null
                ? p8rAppearance.Text("preview.title").Replace("{item}", subject).Replace("{reason}", reason)
                : PlacementFeedbackMapper.GetEditingMessage(subject, reason);
            currentEditingInvalid = invalid;
            EditingDiagnosticIds = Array.AsReadOnly((diagnosticIds ?? Array.Empty<string>()).ToArray());
            PresentCurrentEditingFeedback();
        }

        private void PresentCurrentEditingFeedback()
        {
            if (string.IsNullOrEmpty(currentEditingMessage)) return;
            var canReturn = activeMode == DecorationModeKind.Furniture || activeMode == DecorationModeKind.WallDecor;
            catalogueView?.SetEditingContext(currentEditingMessage, canReturn);
            if (canReturn && actionBarView?.IsVisible == true)
                actionBarView.ShowEditingFeedback(currentEditingMessage, currentEditingInvalid);
        }

        private void ClearEditingFeedbackIfPreviewEnded()
        {
            validationMessageView?.SetPreviewPending(HasAnyActivePreview());
            if (HasAnyActivePreview()) return;
            RefreshSurfaceCatalogueState();
            currentEditingMessage = null;
            currentEditingInvalid = false;
            EditingDiagnosticIds = Array.Empty<string>();
            catalogueView?.SetEditingContext(null, false);
        }

        private bool EditingModalOwnsInput() => functionalSurfaceStoreConfirmationPending
            || storeModalView != null && storeModalView.IsOpen
            || exitModalView != null && exitModalView.gameObject.activeInHierarchy
            || session?.State == DecorationSessionState.ConfirmingStore
            || wallMountedSession?.ActivePreview?.IsStoreConfirmationPending == true;

        private void ExplainEditingRestriction()
        {
            if (functionalSurfaceSession == null || !HasAnyActivePreview() || EditingModalOwnsInput()) return;
            if (string.IsNullOrEmpty(currentEditingMessage)) RefreshEditingFeedback();
            catalogueView?.ExplainEditingRestriction();
            if ((activeMode == DecorationModeKind.Furniture || activeMode == DecorationModeKind.WallDecor)
                && actionBarView?.IsVisible == true)
                actionBarView.ShowEditingFeedback(currentEditingMessage + "\n"
                    + (p8rAppearance != null
                        ? p8rAppearance.Text("preview.locked_tabs") : PlacementFeedbackMapper.FinishEditingFirst), currentEditingInvalid);
        }

        private void HandleReturnToEditingRequested()
        {
            if (!isOpen || !HasAnyActivePreview() || EditingModalOwnsInput()
                || !CanAcceptActionBarRequest()
                || catalogueView?.State != DecorationCatalogueState.Expanded) return;
            var message = currentEditingMessage;
            var invalid = currentEditingInvalid;
            var diagnosticIds = EditingDiagnosticIds;
            // Restore only the chrome. No Confirm, Cancel, new selection or queued request.
            // 只恢复编辑 UI，不确认、不取消，也不替换当前 Preview。
            if (functionalSurfaceSession?.ActivePreview != null)
            {
                ShowFunctionalSurfacePreviewChrome();
                RefreshFunctionalSurfacePreviewViews();
            }
            else if (activeMode == DecorationModeKind.Furniture)
            {
                catalogueView.ShowCollapsedHandle();
                catalogueView.SetSheetState(DecorationSheetState.CompactPreview, true);
                ShowActionForActivePreview();
            }
            else ShowPhase7ActionForActivePreview();
            currentEditingMessage = message;
            currentEditingInvalid = invalid;
            EditingDiagnosticIds = diagnosticIds;
            PresentCurrentEditingFeedback();
        }

        private bool HasAnyActivePreview()
        {
            return session?.ActivePreview != null
                || surfaceSession?.ActivePreview != null
                || wallMountedSession?.ActivePreview != null
                || functionalSurfaceSession?.ActivePreview != null;
        }

        private DecorationTouchHit ClassifyPrimaryBegan(Vector2 screenPosition)
        {
            return ClassifyPrimaryHit(screenPosition, includeWallPreview: true);
        }

        private DecorationTouchHit ClassifyPrimaryHit(Vector2 screenPosition, bool includeWallPreview)
        {
            if (storeModalView != null && storeModalView.IsOpen)
            {
                return new DecorationTouchHit(DecorationTouchHitKind.Ui);
            }

            if (IsUiAt(screenPosition))
            {
                return new DecorationTouchHit(DecorationTouchHitKind.Ui);
            }

            if (targetCamera == null)
            {
                return new DecorationTouchHit(DecorationTouchHitKind.Scene);
            }

            var modeRay = targetCamera.ScreenPointToRay(screenPosition);
            // Preview colliders are intentionally disabled. Grab its visible representation only on Began;
            // Current must still find the real wall Slot instead of sticking to the moving ghost.
            // 按下时抓取可见墙饰；移动时找真实墙格。UI 优先，空白区域不扩成拖动区。
            if (includeWallPreview && activeMode == DecorationModeKind.WallDecor
                && wallMountedSession?.ActivePreview != null
                && !string.IsNullOrEmpty(wallMountedDisplaySurfaceId)
                && TryGetRepresentationHitDistance(wallMountedProjectionView?.CurrentGhost, modeRay, out _))
            {
                return new DecorationTouchHit(
                    DecorationTouchHitKind.WallSlot,
                    targetId: $"{wallMountedDisplaySurfaceId}:{wallMountedDisplayPosition.Column}:{wallMountedDisplayPosition.Row}",
                    surfaceId: wallMountedDisplaySurfaceId,
                    wallSlotPosition: wallMountedDisplayPosition);
            }

            if (activeMode == DecorationModeKind.Floor)
            {
                if (floorCollider != null
                    && floorCollider.Raycast(modeRay, out _, Mathf.Infinity)
                    && TryProjectScreenToGrid(screenPosition, out var floorPosition))
                {
                    return new DecorationTouchHit(
                        DecorationTouchHitKind.FloorGrid,
                        targetId: $"floor.{floorPosition.X}.{floorPosition.Y}",
                        floorPosition: floorPosition);
                }

                return new DecorationTouchHit(DecorationTouchHitKind.Scene);
            }

            if (activeMode == DecorationModeKind.Wall
                || activeMode == DecorationModeKind.WallDecor)
            {
                var wallHits = Physics.RaycastAll(
                    modeRay,
                    Mathf.Infinity,
                    ~0,
                    QueryTriggerInteraction.Collide);
                Array.Sort(wallHits, CompareRaycastHitsByDistance);
                for (var index = 0; index < wallHits.Length; index++)
                {
                    if (activeMode == DecorationModeKind.WallDecor
                        && wallMountedSceneRegistry != null
                        && wallMountedSceneRegistry.TryGetInstanceId(
                            wallHits[index].collider,
                            out var mountedInstanceId))
                    {
                        if (includeWallPreview || wallMountedSession?.ActivePreview == null)
                        {
                            return new DecorationTouchHit(
                                DecorationTouchHitKind.WallMounted,
                                targetId: mountedInstanceId);
                        }

                        // During a preview drag, use the wall behind the confirmed item.
                        // 墙饰的 parent 也是墙，必须跳过整个 hit，不能拿模型表面算墙格。
                        continue;
                    }

                    var authoring = wallHits[index].collider
                        .GetComponentInParent<WallSurfaceAuthoring>();
                    if (authoring == null)
                    {
                        continue;
                    }

                    if (activeMode == DecorationModeKind.Wall)
                    {
                        return new DecorationTouchHit(
                            DecorationTouchHitKind.WallSurface,
                            targetId: authoring.SurfaceId,
                            surfaceId: authoring.SurfaceId);
                    }

                    if (wallMountedSession?.ActivePreview == null)
                    {
                        return new DecorationTouchHit(DecorationTouchHitKind.Scene);
                    }

                    var local = authoring.transform.InverseTransformPoint(wallHits[index].point);
                    var column = Mathf.FloorToInt(
                        (local.x + authoring.Columns * authoring.SlotSize * 0.5f)
                        / authoring.SlotSize);
                    var row = Mathf.FloorToInt(local.y / authoring.SlotSize);
                    if (column >= 0 && column < authoring.Columns
                        && row >= 0 && row < authoring.Rows)
                    {
                        var slot = new WallSlotPosition(column, row);
                        return new DecorationTouchHit(
                            DecorationTouchHitKind.WallSlot,
                            targetId: $"{authoring.SurfaceId}:{column}:{row}",
                            surfaceId: authoring.SurfaceId,
                            wallSlotPosition: slot);
                    }

                    return new DecorationTouchHit(DecorationTouchHitKind.Scene);
                }

                return new DecorationTouchHit(DecorationTouchHitKind.Scene);
            }

            if (activeMode == DecorationModeKind.Furniture)
            {
                if (functionalSurfaceSession?.ActivePreview != null
                    && TryFindFunctionalSurfaceAddressAtScreen(
                        screenPosition,
                        out var previewAddress))
                {
                    return new DecorationTouchHit(
                        DecorationTouchHitKind.FunctionalSurface,
                        targetId: functionalSurfaceSession.ActivePreview.InstanceId,
                        functionalSurfaceAddress: previewAddress);
                }

                if (functionalSurfaceSession?.ActivePreview == null
                    && TryGetConfirmedFunctionalSurfaceHit(modeRay, out var functionalHit))
                {
                    return functionalHit;
                }

                if (functionalSurfaceSession?.ActivePreview != null
                    && TryProjectScreenToGrid(screenPosition, out var mountedFloorCell))
                {
                    // Ghost colliders are disabled, so use its visible renderer bounds to regrab.
                    // 只有点到悬浮模型才重新拖动；空白地面仍归 Camera gesture。
                    var functionalGhost = functionalSurfaceSession.ActivePreview.Kind
                        == FunctionalSurfacePreviewKind.MountedEquipment
                        ? surfaceMountedPreviewView?.CurrentGhost
                        : pickUpPointIndicatorView?.CurrentPreview?.transform
                            .Find("InvertedSquarePyramid")?.gameObject;
                    var hitsGhost = TryGetRepresentationHitDistance(
                        functionalGhost, modeRay, out _);
                    return new DecorationTouchHit(
                        hitsGhost ? DecorationTouchHitKind.FunctionalSurface : DecorationTouchHitKind.Scene,
                        targetId: hitsGhost ? functionalSurfaceSession.ActivePreview.InstanceId : null,
                        floorPosition: mountedFloorCell);
                }
            }

            var preview = session?.ActivePreview;
            if (preview != null && IsScreenPointInsideActivePreview(screenPosition))
            {
                return new DecorationTouchHit(
                    DecorationTouchHitKind.Furniture,
                    preview.SourceInstanceId);
            }

            if (preview != null
                && TryProjectScreenToGrid(screenPosition, out var previewCell))
            {
                var previewCells = layoutRuntime.Layout.GetFurnitureFootprintCells(
                    preview.DefinitionId,
                    preview.ProposedPosition,
                    preview.ProposedRotation);
                for (var index = 0; index < previewCells.Count; index++)
                {
                    if (previewCells[index] == previewCell)
                    {
                        return new DecorationTouchHit(
                            DecorationTouchHitKind.Furniture,
                            preview.SourceInstanceId);
                    }
                }
            }

            var ray = targetCamera.ScreenPointToRay(screenPosition);
            if (TryGetVisibleFurnitureHit(ray, out var visibleInstanceId))
            {
                return new DecorationTouchHit(
                    DecorationTouchHitKind.Furniture,
                    visibleInstanceId);
            }

            // The formal grid owns selection inside an occupied cell. A neighbouring
            // furniture collider may visually overlap that screen area, especially for
            // differently sized counters, but it must not steal the smaller item's cell.
            if (TryProjectScreenToGrid(screenPosition, out var occupiedCell)
                && layoutRuntime.Layout.TryGetOccupant(
                    occupiedCell,
                    out var occupiedInstanceId)
                && sceneRegistry.TryGet(occupiedInstanceId, out var occupiedRepresentation)
                && occupiedRepresentation != null
                && occupiedRepresentation.activeInHierarchy)
            {
                return new DecorationTouchHit(
                    DecorationTouchHitKind.Furniture,
                    occupiedInstanceId);
            }

            var hits = Physics.RaycastAll(ray, Mathf.Infinity, ~0, QueryTriggerInteraction.Collide);
            Array.Sort(hits, CompareRaycastHitsByDistance);
            formalHitDistances.Clear();
            var configuredFloorHit = false;
            for (var index = 0; index < hits.Length; index++)
            {
                var hit = hits[index];
                if (hit.collider == floorCollider)
                {
                    configuredFloorHit = true;
                }

                if (!sceneRegistry.TryGetInstanceId(hit.collider, out var instanceId)
                    || !sceneRegistry.TryGet(instanceId, out var representation)
                    || representation == null
                    || !representation.activeInHierarchy)
                {
                    continue;
                }

                if (!formalHitDistances.TryGetValue(instanceId, out var priorDistance)
                    || hit.distance < priorDistance)
                {
                    formalHitDistances[instanceId] = hit.distance;
                }
            }

            string bestInstanceId = null;
            var bestDistance = float.PositiveInfinity;
            foreach (var pair in formalHitDistances)
            {
                var distanceOrder = pair.Value.CompareTo(bestDistance);
                if (distanceOrder < 0
                    || (distanceOrder == 0
                        && (bestInstanceId == null
                            || string.CompareOrdinal(pair.Key, bestInstanceId) < 0)))
                {
                    bestInstanceId = pair.Key;
                    bestDistance = pair.Value;
                }
            }

            if (bestInstanceId != null)
            {
                return new DecorationTouchHit(
                    DecorationTouchHitKind.Furniture,
                    bestInstanceId);
            }

            // Some generated furniture visuals have a collider silhouette that does not
            // cover the logical cell centre from every camera angle. When the floor was
            // hit, use the authoritative non-overlapping layout footprint as a fallback.
            if (configuredFloorHit
                && TryProjectScreenToGrid(screenPosition, out var formalCell))
            {
                var instances = layoutRuntime.Layout.FurnitureInstances;
                for (var instanceIndex = 0; instanceIndex < instances.Count; instanceIndex++)
                {
                    var instance = instances[instanceIndex];
                    if (!sceneRegistry.TryGet(instance.InstanceId, out var representation)
                        || representation == null
                        || !representation.activeInHierarchy)
                    {
                        continue;
                    }

                    var cells = layoutRuntime.Layout.GetFurnitureFootprintCells(
                        instance.DefinitionId,
                        instance.Position,
                        instance.Rotation);
                    for (var cellIndex = 0; cellIndex < cells.Count; cellIndex++)
                    {
                        if (cells[cellIndex] == formalCell)
                        {
                            return new DecorationTouchHit(
                                DecorationTouchHitKind.Furniture,
                                instance.InstanceId);
                        }
                    }
                }
            }

            return configuredFloorHit
                ? new DecorationTouchHit(DecorationTouchHitKind.Scene)
                : default;
        }

        private bool TryGetConfirmedFunctionalSurfaceHit(
            Ray ray,
            out DecorationTouchHit hit)
        {
            hit = default;
            var layout = layoutRuntime?.FunctionalSurfaceLayout;
            if (layout == null)
            {
                return false;
            }

            var bestDistance = float.PositiveInfinity;
            foreach (var instance in layout.MountedInstances)
            {
                if (surfaceMountedSceneRegistry != null
                    && surfaceMountedSceneRegistry.TryGet(instance.InstanceId, out var representation)
                    && TryGetRepresentationHitDistance(representation, ray, out var distance)
                    && distance < bestDistance)
                {
                    bestDistance = distance;
                    hit = new DecorationTouchHit(
                        DecorationTouchHitKind.FunctionalSurface,
                        targetId: instance.InstanceId,
                        functionalSurfaceAddress: instance.Address);
                }
            }

            foreach (var point in layout.PickUpPoints)
            {
                if (pickUpPointIndicatorView != null
                    && pickUpPointIndicatorView.TryGet(point.InstanceId, out var representation)
                    && TryGetRepresentationHitDistance(representation, ray, out var distance)
                    && distance < bestDistance)
                {
                    bestDistance = distance;
                    hit = new DecorationTouchHit(
                        DecorationTouchHitKind.FunctionalSurface,
                        targetId: point.InstanceId,
                        functionalSurfaceAddress: point.Address);
                }
            }

            return bestDistance < float.PositiveInfinity;
        }

        private static bool TryGetRepresentationHitDistance(
            GameObject representation,
            Ray ray,
            out float distance)
        {
            distance = float.PositiveInfinity;
            if (representation == null || !representation.activeInHierarchy)
            {
                return false;
            }

            foreach (var renderer in representation.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer != null
                    && renderer.enabled
                    && renderer.gameObject.activeInHierarchy
                    && renderer.bounds.IntersectRay(ray, out var candidate)
                    && candidate < distance)
                {
                    distance = candidate;
                }
            }
            return distance < float.PositiveInfinity;
        }

        private bool TryFindFunctionalSurfaceAddressAtScreen(
            Vector2 screenPosition,
            out SurfaceSlotAddress address)
        {
            address = default;
            if (targetCamera == null
                || sceneRegistry == null
                || layoutRuntime?.Layout == null
                || layoutRuntime.SurfaceSlotCatalog == null)
            {
                return false;
            }

            const float maximumDistancePixels = 72f;
            var bestDistanceSquared = maximumDistancePixels * maximumDistancePixels;
            var ray = targetCamera.ScreenPointToRay(screenPosition);
            var halfCell = layoutRuntime.Layout.GridSettings.CellSize * .5f;
            var nearestTableDistance = float.PositiveInfinity;
            var foundTable = false;
            var found = false;
            foreach (var support in layoutRuntime.Layout.FurnitureInstances)
            {
                if (!sceneRegistry.TryGet(support.InstanceId, out var representation)
                    || representation == null || !representation.activeInHierarchy)
                {
                    continue;
                }

                var markers = representation.GetComponentsInChildren<SurfaceSlotMarker>(true);
                foreach (var slot in layoutRuntime.SurfaceSlotCatalog
                    .GetForSupport(support.DefinitionId))
                {
                    var marker = markers
                        .FirstOrDefault(candidate => string.Equals(
                            candidate.SlotId,
                            slot.SlotId,
                            StringComparison.Ordinal));
                    if (marker == null || !marker.gameObject.activeInHierarchy)
                    {
                        continue;
                    }

                    var projected = targetCamera.WorldToScreenPoint(marker.transform.position);
                    if (projected.z <= 0f)
                    {
                        continue;
                    }

                    var distanceSquared = ((Vector2)projected - screenPosition).sqrMagnitude;
                    var candidateAddress = new SurfaceSlotAddress(support.InstanceId, slot.SlotId);
                    var table = representation.transform;
                    var plane = new Plane(table.up, marker.transform.position);
                    var onTable = false;
                    if (plane.Raycast(ray, out var tableDistance))
                    {
                        var offset = ray.GetPoint(tableDistance) - marker.transform.position;
                        onTable = Mathf.Abs(Vector3.Dot(offset, table.right)) <= halfCell
                            && Mathf.Abs(Vector3.Dot(offset, table.forward)) <= halfCell;
                    }
                    // Test the whole rotated tabletop cell first, independently of zoom.
                    // 优先命中完整台面格子；远近镜头都不会在角落掉回地面。
                    if (onTable)
                    {
                        var sameDepth = Mathf.Approximately(tableDistance, nearestTableDistance);
                        var isCurrent = functionalSurfaceSession?.ActivePreview != null
                            && candidateAddress.Equals(functionalSurfaceSession.ActivePreview.Address);
                        if (!foundTable || (!sameDepth && tableDistance < nearestTableDistance)
                            || (sameDepth && isCurrent))
                        {
                            nearestTableDistance = tableDistance;
                            address = candidateAddress;
                        }
                        foundTable = found = true;
                    }
                    // Preserve the existing near-slot touch tolerance outside the tabletop.
                    // 台面外仍保留原有近距离吸附容错，但不能抢走真实台面命中。
                    else if (!foundTable && distanceSquared <= bestDistanceSquared)
                    {
                        bestDistanceSquared = distanceSquared;
                        address = candidateAddress;
                        found = true;
                    }
                }
            }
            return found;
        }

        private bool TryGetVisibleFurnitureHit(Ray ray, out string instanceId)
        {
            instanceId = null;
            var bestDistance = float.PositiveInfinity;
            var instances = layoutRuntime.Layout.FurnitureInstances;
            for (var instanceIndex = 0; instanceIndex < instances.Count; instanceIndex++)
            {
                var candidateId = instances[instanceIndex].InstanceId;
                if (!sceneRegistry.TryGet(candidateId, out var representation)
                    || representation == null
                    || !representation.activeInHierarchy)
                {
                    continue;
                }

                var renderers = representation.GetComponentsInChildren<Renderer>(true);
                for (var rendererIndex = 0; rendererIndex < renderers.Length; rendererIndex++)
                {
                    var renderer = renderers[rendererIndex];
                    if (renderer == null
                        || !renderer.enabled
                        || !renderer.gameObject.activeInHierarchy
                        || !renderer.bounds.IntersectRay(ray, out var distance))
                    {
                        continue;
                    }

                    var distanceOrder = distance.CompareTo(bestDistance);
                    if (distanceOrder < 0
                        || (distanceOrder == 0
                            && (instanceId == null
                                || string.CompareOrdinal(candidateId, instanceId) < 0)))
                    {
                        instanceId = candidateId;
                        bestDistance = distance;
                    }
                }
            }

            return instanceId != null;
        }

        private bool IsScreenPointInsideActivePreview(Vector2 screenPosition)
        {
            if (targetCamera == null
                || previewView == null
                || !previewView.TryGetWorldBounds(out var bounds))
            {
                return false;
            }

            var min = bounds.min;
            var max = bounds.max;
            previewHitCorners[0] = new Vector3(min.x, min.y, min.z);
            previewHitCorners[1] = new Vector3(min.x, min.y, max.z);
            previewHitCorners[2] = new Vector3(min.x, max.y, min.z);
            previewHitCorners[3] = new Vector3(min.x, max.y, max.z);
            previewHitCorners[4] = new Vector3(max.x, min.y, min.z);
            previewHitCorners[5] = new Vector3(max.x, min.y, max.z);
            previewHitCorners[6] = new Vector3(max.x, max.y, min.z);
            previewHitCorners[7] = new Vector3(max.x, max.y, max.z);

            var screenMin = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var screenMax = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            for (var index = 0; index < previewHitCorners.Length; index++)
            {
                var projected = targetCamera.WorldToScreenPoint(previewHitCorners[index]);
                if (projected.z <= 0f)
                {
                    return false;
                }

                screenMin = Vector2.Min(screenMin, projected);
                screenMax = Vector2.Max(screenMax, projected);
            }

            const float paddingPixels = 8f;
            screenMin -= Vector2.one * paddingPixels;
            screenMax += Vector2.one * paddingPixels;
            return screenPosition.x >= screenMin.x
                && screenPosition.x <= screenMax.x
                && screenPosition.y >= screenMin.y
                && screenPosition.y <= screenMax.y;
        }

        private bool IsUiAt(Vector2 screenPosition)
        {
            var eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                return false;
            }

            uiRaycastResults.Clear();
            if (!ReferenceEquals(uiPointerEventSystem, eventSystem)
                || uiPointerEventData == null)
            {
                uiPointerEventSystem = eventSystem;
                uiPointerEventData = new PointerEventData(eventSystem);
            }
            else
            {
                uiPointerEventData.Reset();
            }

            uiPointerEventData.position = screenPosition;
            eventSystem.RaycastAll(uiPointerEventData, uiRaycastResults);
            for (var index = 0; index < uiRaycastResults.Count; index++)
            {
                if (uiRaycastResults[index].module is GraphicRaycaster raycaster
                    && raycaster.isActiveAndEnabled
                    && raycaster.gameObject.activeInHierarchy)
                {
                    return true;
                }
            }

            return false;
        }

        private bool TryProjectScreenToGrid(
            Vector2 screenPosition,
            out GridPosition position)
        {
            if (targetCamera == null)
            {
                position = default;
                return false;
            }

            return TryRayToGrid(targetCamera.ScreenPointToRay(screenPosition), out position);
        }

        private bool TryRayToGrid(Ray ray, out GridPosition position)
        {
            if (gridRoot == null || gridSpace.Settings == null)
            {
                position = default;
                return false;
            }

            var plane = new Plane(gridRoot.up, gridRoot.position);
            if (!plane.Raycast(ray, out var distance) || distance < 0f)
            {
                position = default;
                return false;
            }

            var local = gridRoot.InverseTransformPoint(ray.GetPoint(distance));
            var cellSize = gridSpace.Settings.CellSize;
            position = new GridPosition(
                checked(gridSpace.Bounds.Origin.X + Mathf.FloorToInt(local.x / cellSize)),
                checked(gridSpace.Bounds.Origin.Y + Mathf.FloorToInt(local.z / cellSize)));
            return true;
        }

        private void CleanupDecorationMode(bool validateNavigation = true)
        {
            if (isCleaningUp || !cleanupRequired)
            {
                return;
            }

            isCleaningUp = true;
            var completedEditedSession = validateNavigation && isOpen && hasConfirmedLayoutChanges;
            try
            {
                isOpen = false;
                currentEditingMessage = null;
                EditingDiagnosticIds = Array.Empty<string>();
                catalogueView?.SetEditingContext(null, false);
                CancelActivePhase7Preview();
                CancelFunctionalSurfacePreview();
                cameraDriver?.StopEdgeAutoPan();
                touchRouter?.Reset();
                mouseSource?.Reset();
                activePointerDeviceFamily = PointerDeviceFamily.None;
                UnsubscribeViewEvents();
                if (storeModalView != null)
                {
                    storeModalView.CloseForOwnerShutdown();
                }
                if (exitModalView != null)
                {
                    exitModalView.Close();
                }
                SetPhase7ChromeVisible(false);
                if (catalogueView != null)
                {
                    catalogueView.Hide();
                }
                if (actionBarView != null)
                {
                    actionBarView.Hide();
                }
                ClearPreviewPresentation();
                if (gridView != null)
                {
                    gridView.HideGrid();
                }
                if (timeControlPanel != null)
                {
                    timeControlPanel.SetDecorationPauseLock(false);
                }

                if (hiddenSourceInstanceId != null
                    && sceneRegistry != null
                    && layoutRuntime != null
                    && layoutRuntime.Layout != null)
                {
                    sceneRegistry.Rebuild(layoutRuntime.Layout.FurnitureInstances);
                }

                hiddenSourceInstanceId = null;
                session?.Exit();
                // Keep the decoration pause until normal validation or teardown suspension finishes.
                // 先阻止恢复营业，再释放装修暂停；Unity 已销毁的 bridge 按 null 处理。
                if (completedEditedSession) ChangedLayoutExitPreparing?.Invoke(CompletedLayoutChangeVersion + 1);
                if (navigationBridge != null)
                {
                    if (validateNavigation) navigationBridge.PrepareExit();
                    else navigationBridge.SuspendForDecorationShutdown();
                }
                validationMessageView?.SetPreviewPending(HasAnyActivePreview());
                if (modeViewHandle != null)
                {
                    modeViewHandle.Close();
                    modeViewHandle = null;
                }
                else if (modeView.IsOpen)
                {
                    modeView.Close();
                }

                if (pauseHandle != null)
                {
                    pauseHandle.Dispose();
                    pauseHandle = null;
                    pauseCoordinator?.TryRestorePendingSpeed();
                }

                sceneInputSuppressionHandle?.Dispose();
                sceneInputSuppressionHandle = null;

                if (cameraStateCaptured && cameraController != null)
                {
                    cameraController.enabled = cameraEnabledBeforeEnter;
                }

                cameraStateCaptured = false;
                touchRouter = null;
                touchSource = null;
                mouseSource = null;
                cleanupRequired = false;
                if (completedEditedSession) CompletedLayoutChangeVersion++;
                hasConfirmedLayoutChanges = false;
            }
            finally
            {
                isCleaningUp = false;
                SyncHudLabel();
            }
        }

        private void SetPhase7ChromeVisible(bool visible)
        {
            if (modeTabsView != null)
                modeTabsView.gameObject.SetActive(visible);
            if (floorRangeView != null)
                floorRangeView.gameObject.SetActive(visible && activeMode == DecorationModeKind.Floor);
            if (!visible && exitModalView != null)
                exitModalView.gameObject.SetActive(false);
        }

        private static float SanitizeNonNegative(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value)
                ? Mathf.Max(0f, value)
                : 0f;
        }

        private enum PointerDeviceFamily
        {
            None,
            Touch,
            Mouse
        }

        private static int CompareRaycastHitsByDistance(RaycastHit left, RaycastHit right)
        {
            return left.distance.CompareTo(right.distance);
        }
    }
}
