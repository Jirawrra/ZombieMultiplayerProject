
using TMPro;
using UnityEngine;

public class WeaponHUD : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private TMP_Text m_WeaponNameText;
    [SerializeField] private TMP_Text m_AmmoText;

    private PlayerWeaponManager m_WeaponManager;

    private void OnEnable()
    {
        PlayerWeaponManager.LocalOwnerSpawned +=
            OnLocalOwnerSpawned;

        PlayerWeaponManager.LocalOwnerDespawned +=
            OnLocalOwnerDespawned;

        FindLocalWeaponManager();
    }

    private void OnDisable()
    {
        PlayerWeaponManager.LocalOwnerSpawned -=
            OnLocalOwnerSpawned;

        PlayerWeaponManager.LocalOwnerDespawned -=
            OnLocalOwnerDespawned;

        UnsubscribeFromWeaponManager();
    }

    private void FindLocalWeaponManager()
    {
        PlayerWeaponManager[] weaponManagers =
            FindObjectsByType<PlayerWeaponManager>(
                FindObjectsSortMode.None);

        foreach (PlayerWeaponManager manager in weaponManagers)
        {
            if (manager.IsSpawned && manager.IsOwner)
            {
                SetWeaponManager(manager);
                return;
            }
        }
    }

    private void OnLocalOwnerSpawned(
        PlayerWeaponManager weaponManager)
    {
        SetWeaponManager(weaponManager);
    }

    private void OnLocalOwnerDespawned(
        PlayerWeaponManager weaponManager)
    {
        if (m_WeaponManager != weaponManager)
            return;

        UnsubscribeFromWeaponManager();
        ClearHUD();
    }

    private void SetWeaponManager(
        PlayerWeaponManager weaponManager)
    {
        if (m_WeaponManager == weaponManager)
        {
            UpdateHUD();
            return;
        }

        UnsubscribeFromWeaponManager();

        m_WeaponManager = weaponManager;
        m_WeaponManager.WeaponStateChanged += UpdateHUD;

        UpdateHUD();
    }

    private void UnsubscribeFromWeaponManager()
    {
        if (m_WeaponManager == null)
            return;

        m_WeaponManager.WeaponStateChanged -= UpdateHUD;
        m_WeaponManager = null;
    }

    private void UpdateHUD()
    {
        if (m_WeaponNameText == null ||
            m_AmmoText == null)
            return;

        if (m_WeaponManager == null ||
            !m_WeaponManager.IsSpawned)
        {
            ClearHUD();
            return;
        }

        WeaponData weaponData =
            m_WeaponManager.EquippedWeaponData;

        if (weaponData == null)
        {
            m_WeaponNameText.text = "No Weapon";
            m_AmmoText.text = "--";
            return;
        }

        m_WeaponNameText.text = weaponData.WeaponName;

        m_AmmoText.text =
            $"{m_WeaponManager.EquippedAmmo} / " +
            $"{weaponData.MaxAmmo}";
    }

    private void ClearHUD()
    {
        if (m_WeaponNameText != null)
            m_WeaponNameText.text = "No Weapon";

        if (m_AmmoText != null)
            m_AmmoText.text = "--";
    }
}
