using AnimalCafe.CafeLoop;
using UnityEngine;
using UnityEngine.UI;

namespace AnimalCafe.Economy
{
    public sealed class EconomyStatusView : MonoBehaviour
    {
        [SerializeField] private CafeLoopController owner;
        [SerializeField] private Text balanceText;

        private CafeLoopController subscribedOwner;

        public void Bind(CafeLoopController loop)
        {
            owner = loop;
            if (Application.isPlaying && isActiveAndEnabled)
                SubscribeAndRefresh();
        }

        private void OnEnable()
        {
            if (Application.isPlaying)
                SubscribeAndRefresh();
        }

        private void OnDisable() => Unsubscribe();

        private void SubscribeAndRefresh()
        {
            if (!ReferenceEquals(subscribedOwner, owner))
            {
                Unsubscribe();
                if (owner != null)
                {
                    subscribedOwner = owner;
                    subscribedOwner.EconomyChanged += Refresh;
                }
            }
            Refresh();
        }

        private void Unsubscribe()
        {
            if (!ReferenceEquals(subscribedOwner, null))
                subscribedOwner.EconomyChanged -= Refresh;
            subscribedOwner = null;
        }

        private void Refresh()
        {
            if (!isActiveAndEnabled || balanceText == null)
                return;

            // 从 owner 读取已提交的余额 / Read the committed balance from the owner.
            var ledger = owner != null ? owner.Economy : null;
            balanceText.text = ledger == null ? "余额暂不可用" : $"{ledger.Snapshot.Balance} Coins";
        }
    }
}
