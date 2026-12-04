
using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

public struct NetworkWeaponEntry :
    INetworkSerializable,
    IEquatable<NetworkWeaponEntry>
{
    public int WeaponIndex;
    public int CurrentAmmo;

    public NetworkWeaponEntry(int weaponIndex, int currentAmmo)
    {
        WeaponIndex = weaponIndex;
        CurrentAmmo = currentAmmo;
    }

    public void NetworkSerialize<T>(BufferSerializer<T> serializer)
        where T : IReaderWriter
    {
        serializer.SerializeValue(ref WeaponIndex);
        serializer.SerializeValue(ref CurrentAmmo);
    }

    public bool Equals(NetworkWeaponEntry other)
    {
        return WeaponIndex == other.WeaponIndex &&
               CurrentAmmo == other.CurrentAmmo;
    }
}

[RequireComponent(typeof(PlayerHealth))]
public class PlayerWeaponManager : NetworkBehaviour
{
    [Header("Weapon Setup")]
    [SerializeField] private WeaponCatalog m_WeaponCatalog;
    [SerializeField] private Transform m_WeaponSocket;
    [SerializeField] private int m_StartingWeaponIndex = -1;

    public event Action WeaponStateChanged;

    public static event Action<PlayerWeaponManager> LocalOwnerSpawned;
    public static event Action<PlayerWeaponManager> LocalOwnerDespawned;

    public int CatalogCount =>
        m_WeaponCatalog != null ? m_WeaponCatalog.Count : 0;

    private NetworkList<NetworkWeaponEntry> m_Inventory =
        new NetworkList<NetworkWeaponEntry>();

    private NetworkVariable<int> m_EquippedIndex =
        new NetworkVariable<int>(
            -1,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private PlayerHealth m_PlayerHealth;
    private GameObject m_EquippedWeaponObject;

    private bool IsPlayerDead =>
        m_PlayerHealth != null && m_PlayerHealth.IsDead;

    public WeaponData EquippedWeaponData =>
        GetWeaponAtInventoryIndex(m_EquippedIndex.Value);

    public WeaponVisual EquippedWeaponVisual =>
        m_EquippedWeaponObject != null
            ? m_EquippedWeaponObject.GetComponent<WeaponVisual>()
            : null;

    public int EquippedAmmo =>
        IsValidInventoryIndex(m_EquippedIndex.Value)
            ? m_Inventory[m_EquippedIndex.Value].CurrentAmmo
            : 0;

    public int WeaponCount => m_Inventory.Count;

    private void Awake()
    {
        m_PlayerHealth = GetComponent<PlayerHealth>();
    }

    public override void OnNetworkSpawn()
    {
        m_EquippedIndex.OnValueChanged += OnEquippedIndexChanged;
        m_Inventory.OnListChanged += OnInventoryChanged;

        if (IsServer)
            SetStartingWeapon();

        RefreshEquippedWeapon();
        NotifyWeaponStateChanged();

        if (IsOwner)
            LocalOwnerSpawned?.Invoke(this);
    }

    public override void OnNetworkDespawn()
    {
        m_EquippedIndex.OnValueChanged -= OnEquippedIndexChanged;
        m_Inventory.OnListChanged -= OnInventoryChanged;

        if (IsOwner)
            LocalOwnerDespawned?.Invoke(this);

        DestroyEquippedWeapon();
    }

    private void OnInventoryChanged(
        NetworkListEvent<NetworkWeaponEntry> changeEvent)
    {
        NotifyWeaponStateChanged();
    }

    private void NotifyWeaponStateChanged()
    {
        WeaponStateChanged?.Invoke();
    }

    private void Update()
    {
        if (!IsSpawned ||
            !IsOwner ||
            IsPlayerDead ||
            Keyboard.current == null)
        {
            return;
        }

        if (Keyboard.current.eKey.wasPressedThisFrame)
        {
            CycleWeaponServerRpc(1);
        }
        else if (Keyboard.current.qKey.wasPressedThisFrame)
        {
            CycleWeaponServerRpc(-1);
        }
    }

    private void SetStartingWeapon()
    {
        if (!IsValidWeaponIndex(m_StartingWeaponIndex))
            return;

        WeaponData data =
            m_WeaponCatalog.GetWeapon(m_StartingWeaponIndex);

        m_Inventory.Add(new NetworkWeaponEntry(
            m_StartingWeaponIndex,
            Mathf.Clamp(data.StartingAmmo, 0, data.MaxAmmo)
        ));

        m_EquippedIndex.Value = 0;
    }

    [Rpc(SendTo.Server)]
    private void CycleWeaponServerRpc(
        int direction,
        RpcParams rpcParams = default)
    {
        if (!IsServer ||
            IsPlayerDead ||
            rpcParams.Receive.SenderClientId != OwnerClientId)
        {
            return;
        }

        if (direction != 1 && direction != -1)
            return;

        if (m_Inventory.Count == 0)
            return;

        int currentIndex = m_EquippedIndex.Value;

        if (currentIndex < 0 || currentIndex >= m_Inventory.Count)
        {
            m_EquippedIndex.Value = 0;
            return;
        }

        int nextIndex =
            (currentIndex + direction + m_Inventory.Count)
            % m_Inventory.Count;

        m_EquippedIndex.Value = nextIndex;
    }

    public bool TryAddWeapon(int weaponIndex, int ammoAmount)
    {
        if (!IsServer ||
            IsPlayerDead ||
            !IsValidWeaponIndex(weaponIndex))
        {
            return false;
        }

        WeaponData data = m_WeaponCatalog.GetWeapon(weaponIndex);

        if (data == null)
            return false;

        for (int i = 0; i < m_Inventory.Count; i++)
        {
            NetworkWeaponEntry entry = m_Inventory[i];

            if (entry.WeaponIndex != weaponIndex)
                continue;

            int previousAmmo = entry.CurrentAmmo;

            entry.CurrentAmmo = Mathf.Clamp(
                entry.CurrentAmmo + Mathf.Max(0, ammoAmount),
                0,
                data.MaxAmmo
            );

            if (entry.CurrentAmmo == previousAmmo)
                return false;

            m_Inventory[i] = entry;
            return true;
        }

        int startingAmmo = Mathf.Clamp(
            ammoAmount,
            0,
            data.MaxAmmo
        );

        m_Inventory.Add(
            new NetworkWeaponEntry(weaponIndex, startingAmmo)
        );

        m_EquippedIndex.Value = m_Inventory.Count - 1;
        return true;
    }

    public bool TryConsumeEquippedAmmo()
    {
        if (!IsServer ||
            IsPlayerDead ||
            !IsValidInventoryIndex(m_EquippedIndex.Value))
        {
            return false;
        }

        NetworkWeaponEntry entry =
            m_Inventory[m_EquippedIndex.Value];

        if (entry.CurrentAmmo <= 0)
            return false;

        entry.CurrentAmmo--;
        m_Inventory[m_EquippedIndex.Value] = entry;

        return true;
    }

    public WeaponData GetWeaponAtInventoryIndex(int inventoryIndex)
    {
        if (!IsValidInventoryIndex(inventoryIndex))
            return null;

        int weaponIndex = m_Inventory[inventoryIndex].WeaponIndex;

        if (!IsValidWeaponIndex(weaponIndex))
            return null;

        return m_WeaponCatalog.GetWeapon(weaponIndex);
    }

    public int GetAmmoAtInventoryIndex(int inventoryIndex)
    {
        if (!IsValidInventoryIndex(inventoryIndex))
            return 0;

        return m_Inventory[inventoryIndex].CurrentAmmo;
    }

    private bool IsValidInventoryIndex(int index)
    {
        return index >= 0 && index < m_Inventory.Count;
    }

    private bool IsValidWeaponIndex(int index)
    {
        return m_WeaponCatalog != null &&
               m_WeaponCatalog.GetWeapon(index) != null;
    }

    private void OnEquippedIndexChanged(
        int previousValue,
        int newValue)
    {
        RefreshEquippedWeapon();
        NotifyWeaponStateChanged();
    }

    private void RefreshEquippedWeapon()
    {
        DestroyEquippedWeapon();

        if (m_WeaponSocket == null)
            return;

        WeaponData data = EquippedWeaponData;

        if (data == null || data.WeaponPrefab == null)
            return;

        m_EquippedWeaponObject = Instantiate(
            data.WeaponPrefab,
            m_WeaponSocket
        );

        m_EquippedWeaponObject.transform.localPosition = Vector3.zero;
        m_EquippedWeaponObject.transform.localRotation = Quaternion.identity;
        m_EquippedWeaponObject.transform.localScale = Vector3.one;
    }

    private void DestroyEquippedWeapon()
    {
        if (m_EquippedWeaponObject == null)
            return;

        Destroy(m_EquippedWeaponObject);
        m_EquippedWeaponObject = null;
    }

    public int EquippedWeaponIndex
    {
        get
        {
            if (!IsValidInventoryIndex(m_EquippedIndex.Value))
                return -1;

            return m_Inventory[m_EquippedIndex.Value].WeaponIndex;
        }
    }

    public WeaponData GetWeaponData(int weaponIndex)
    {
        if (!IsValidWeaponIndex(weaponIndex))
            return null;

        return m_WeaponCatalog.GetWeapon(weaponIndex);
    }

    public bool OwnsWeapon(int weaponIndex)
    {
        if (!IsValidWeaponIndex(weaponIndex))
            return false;

        for (int i = 0; i < m_Inventory.Count; i++)
        {
            if (m_Inventory[i].WeaponIndex == weaponIndex)
                return true;
        }

        return false;
    }
}
