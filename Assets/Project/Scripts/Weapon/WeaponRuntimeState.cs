
public class WeaponRuntimeState
{
    public WeaponData Data { get; }
    public int CurrentAmmo { get; private set; }

    public WeaponRuntimeState(WeaponData data)
    {
        Data = data;

        if (data == null)
        {
            CurrentAmmo = 0;
            return;
        }

        CurrentAmmo = UnityEngine.Mathf.Clamp(
            data.StartingAmmo,
            0,
            data.MaxAmmo
        );
    }

    public bool TryConsumeAmmo()
    {
        if (Data == null || CurrentAmmo <= 0)
            return false;

        CurrentAmmo--;
        return true;
    }

    public int AddAmmo(int amount)
    {
        if (Data == null || amount <= 0)
            return 0;

        int previousAmmo = CurrentAmmo;

        CurrentAmmo = UnityEngine.Mathf.Clamp(
            CurrentAmmo + amount,
            0,
            Data.MaxAmmo
        );

        return CurrentAmmo - previousAmmo;
    }

    public bool HasAmmo => CurrentAmmo > 0;
}
