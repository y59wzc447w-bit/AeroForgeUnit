using UnityEngine;

namespace AeroForge
{
    public enum AdminItemType
    {
        SuperEngine,
        HyperEngine,
        TitanWing,
        SuperRotor
    }

    /// <summary>Persistent local inventory for items awarded by the Admin Abuse panel.</summary>
    public sealed class AdminItemInventory : MonoBehaviour
    {
        private const string KeyPrefix = "AeroForge_AdminInventory_";

        public static AdminItemInventory Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
        }

        public int GetCount(AdminItemType item)
        {
            return Mathf.Max(0, PlayerPrefs.GetInt(KeyPrefix + item, 0));
        }

        public void AddItem(AdminItemType item, int amount)
        {
            if (amount <= 0) return;
            int next = Mathf.Clamp(GetCount(item) + amount, 0, 999);
            PlayerPrefs.SetInt(KeyPrefix + item, next);
            PlayerPrefs.Save();
        }

        public bool TryConsume(AdminItemType item)
        {
            int count = GetCount(item);
            if (count <= 0) return false;

            PlayerPrefs.SetInt(KeyPrefix + item, count - 1);
            PlayerPrefs.Save();
            return true;
        }

        public static string DisplayName(AdminItemType item)
        {
            switch (item)
            {
                case AdminItemType.SuperEngine: return "Супердвигатель";
                case AdminItemType.HyperEngine: return "Гипердвигатель";
                case AdminItemType.TitanWing: return "Титан-крыло";
                case AdminItemType.SuperRotor: return "Суперротор";
                default: return item.ToString();
            }
        }
    }
}
