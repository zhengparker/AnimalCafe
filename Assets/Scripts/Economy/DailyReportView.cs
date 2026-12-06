using AnimalCafe.CafeLoop;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using UiNavigation = UnityEngine.UI.Navigation;

namespace AnimalCafe.Economy
{
    public sealed class DailyReportView : MonoBehaviour, IPointerDownHandler
    {
        [SerializeField] private CafeLoopController owner;
        [SerializeField] private Button openButton;
        [SerializeField] private GameObject panel;
        [SerializeField] private Text dayText;
        [SerializeField] private Text soldText;
        [SerializeField] private Text revenueText;
        [SerializeField] private Button previousButton;
        [SerializeField] private Button nextButton;
        [SerializeField] private Button closeButton;

        private CafeLoopController subscribedOwner;
        private long selectedDay;
        private InputAction cancelAction;

        // 调用方先做 Graphic raycast / Match only inside the visible report, including its background.
        public bool OwnsPanelTarget(Transform target) => isActiveAndEnabled &&
            panel != null && panel.activeInHierarchy && target != null && target.IsChildOf(panel.transform);

        void IPointerDownHandler.OnPointerDown(PointerEventData eventData)
        {
            var target = eventData.pointerCurrentRaycast.gameObject;
            if (target == null || !OwnsPanelTarget(target.transform))
                return;

            // EventSystem may clear focus before dispatching the background press. / 在底板按下时恢复日报焦点。
            var selection = EventSystem.current?.currentSelectedGameObject;
            if (selection == null || !OwnsPanelTarget(selection.transform))
                Focus(closeButton);
        }

        public void Bind(CafeLoopController loop)
        {
            if (!ReferenceEquals(owner, loop))
                selectedDay = 0;

            owner = loop;
            if (Application.isPlaying && isActiveAndEnabled)
            {
                Subscribe();
                Refresh();
            }
        }

        private void OnEnable()
        {
            if (!Application.isPlaying)
                return;

            HideReport();
            Subscribe();
            if (openButton != null) openButton.onClick.AddListener(OpenReport);
            if (previousButton != null) previousButton.onClick.AddListener(PreviousDay);
            if (nextButton != null) nextButton.onClick.AddListener(NextDay);
            if (closeButton != null) closeButton.onClick.AddListener(CloseReport);
        }

        private void OnDisable()
        {
            Unsubscribe();
            if (openButton != null) openButton.onClick.RemoveListener(OpenReport);
            if (previousButton != null) previousButton.onClick.RemoveListener(PreviousDay);
            if (nextButton != null) nextButton.onClick.RemoveListener(NextDay);
            if (closeButton != null) closeButton.onClick.RemoveListener(CloseReport);
            if (Application.isPlaying) HideReport();
            else StopListeningForBack();
        }

        private void Subscribe()
        {
            if (ReferenceEquals(subscribedOwner, owner))
                return;

            Unsubscribe();
            if (owner != null)
            {
                subscribedOwner = owner;
                subscribedOwner.EconomyChanged += Refresh;
            }
        }

        private void Unsubscribe()
        {
            if (!ReferenceEquals(subscribedOwner, null))
                subscribedOwner.EconomyChanged -= Refresh;
            subscribedOwner = null;
        }

        private void OpenReport()
        {
            if (panel == null || panel.activeSelf)
                return;

            panel.SetActive(true);
            Refresh();
            Focus(closeButton);

            // 复用 EventSystem 的 Back action / Use the existing UI Cancel binding.
            var inputModule = EventSystem.current?.currentInputModule as InputSystemUIInputModule;
            cancelAction = inputModule?.cancel?.action;
            if (cancelAction != null) cancelAction.performed += Back;
        }

        private void Back(InputAction.CallbackContext context) => CloseReport();

        private void CloseReport()
        {
            HideReport();
            Focus(openButton);
        }

        private void HideReport()
        {
            StopListeningForBack();
            selectedDay = 0;
            if (panel == null || !panel.activeSelf)
                return;

            var events = EventSystem.current;
            var selection = events?.currentSelectedGameObject;
            if (selection != null && selection.transform.IsChildOf(panel.transform))
                events.SetSelectedGameObject(null);
            panel.SetActive(false);
        }

        private void StopListeningForBack()
        {
            if (cancelAction != null) cancelAction.performed -= Back;
            cancelAction = null;
        }

        private void PreviousDay()
        {
            if (previousButton == null || !previousButton.IsInteractable())
                return;

            selectedDay--;
            Refresh();
        }

        private void NextDay()
        {
            if (nextButton == null || !nextButton.IsInteractable())
                return;

            selectedDay++;
            Refresh();
        }

        private void Refresh()
        {
            if (!isActiveAndEnabled || panel == null || !panel.activeSelf)
                return;

            var ledger = owner != null ? owner.Economy : null;
            var reports = ledger?.Reports;
            if (reports == null || reports.Count == 0)
            {
                Render(null, ledger == null ? "日报暂不可用" : "暂无已归档日报");
                UpdateNavigation(false, false);
                return;
            }

            // 打开时选最近归档日，查看历史时保留选择 / Preserve the chosen archived day while open.
            var latest = reports[reports.Count - 1];
            if (!ledger.TryGetReport(selectedDay, out var report))
                report = latest;

            selectedDay = report.DayNumber;
            Render(report, $"Day {selectedDay}");
            UpdateNavigation(selectedDay > reports[0].DayNumber, selectedDay < latest.DayNumber);
        }

        private void Render(DailyReportSnapshot? report, string heading)
        {
            if (dayText != null) dayText.text = heading;
            SetMetric(soldText, report.HasValue ? $"卖出 {report.Value.SoldCount} 杯" : null);
            SetMetric(revenueText, report.HasValue ? $"收益 {report.Value.NetRevenue} Coins" : null);
        }

        private static void SetMetric(Text label, string value)
        {
            if (label == null)
                return;

            label.text = value ?? string.Empty;
            label.gameObject.SetActive(value != null);
        }

        private void UpdateNavigation(bool canGoPrevious, bool canGoNext)
        {
            // Selectable clears its selection when disabled. / 先读取将被禁用按钮的焦点。
            var selected = EventSystem.current?.currentSelectedGameObject;
            SetDayButtonAvailability(previousButton, canGoPrevious);
            SetDayButtonAvailability(nextButton, canGoNext);

            var previous = canGoPrevious ? previousButton : null;
            var next = canGoNext ? nextButton : null;
            SetNeighbors(previousButton, closeButton, next != null ? next : closeButton);
            SetNeighbors(nextButton, previous != null ? previous : closeButton, closeButton);
            SetNeighbors(closeButton, next != null ? next : previous, previous != null ? previous : next);

            if (selected != null &&
                ((!canGoPrevious && previousButton != null && selected == previousButton.gameObject) ||
                 (!canGoNext && nextButton != null && selected == nextButton.gameObject)))
                Focus(closeButton);
        }

        private static void SetDayButtonAvailability(Button button, bool available)
        {
            if (button == null)
                return;

            button.interactable = available;
            // Disabled controls leave presses to the report background. / 禁用日期按钮由底板接收按下。
            if (button.targetGraphic != null)
                button.targetGraphic.raycastTarget = available;
        }

        private static void SetNeighbors(Button button, Button left, Button right)
        {
            if (button == null)
                return;

            button.navigation = new UiNavigation
            {
                mode = UiNavigation.Mode.Explicit,
                selectOnLeft = left,
                selectOnRight = right
            };
        }

        private static void Focus(Button button)
        {
            if (button != null && button.IsActive() && button.IsInteractable())
                button.Select();
        }
    }
}
