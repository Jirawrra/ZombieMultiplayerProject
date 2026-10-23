
using System.Collections;
using UnityEngine;

public class DamageFlash : MonoBehaviour
{
    [Header("Flash Settings")]
    [SerializeField] private Color m_FlashColor = Color.white;

    [SerializeField, Min(0f)]
    private float m_FlashDuration = 0.1f;

    [SerializeField, Range(0f, 1f)]
    private float m_FlashIntensity = 1f;

    private static readonly int BaseColorId =
        Shader.PropertyToID("_BaseColor");

    private static readonly int ColorId =
        Shader.PropertyToID("_Color");

    private MaterialPropertyBlock m_PropertyBlock;
    private Coroutine m_FlashRoutine;
    private RendererColorInfo[] m_RendererColors;

    private class RendererColorInfo
    {
        public Renderer Renderer;
        public int MaterialIndex;
        public int ColorPropertyId;
        public Color OriginalColor;
    }

    private void Awake()
    {
        m_PropertyBlock = new MaterialPropertyBlock();
        CacheOriginalColors();
    }

    private void CacheOriginalColors()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        var colorInfos = new System.Collections.Generic.List<RendererColorInfo>();

        foreach (Renderer targetRenderer in renderers)
        {
            Material[] materials = targetRenderer.sharedMaterials;

            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];

                if (material == null)
                    continue;

                int colorPropertyId;

                if (material.HasProperty(BaseColorId))
                    colorPropertyId = BaseColorId;
                else if (material.HasProperty(ColorId))
                    colorPropertyId = ColorId;
                else
                    continue;

                colorInfos.Add(new RendererColorInfo
                {
                    Renderer = targetRenderer,
                    MaterialIndex = i,
                    ColorPropertyId = colorPropertyId,
                    OriginalColor = material.GetColor(colorPropertyId)
                });
            }
        }

        m_RendererColors = colorInfos.ToArray();
    }

    public void PlayFlash()
    {
        if (m_FlashRoutine != null)
            StopCoroutine(m_FlashRoutine);

        m_FlashRoutine = StartCoroutine(FlashRoutine());
    }

    private IEnumerator FlashRoutine()
    {
        SetFlash(m_FlashIntensity);

        yield return new WaitForSeconds(m_FlashDuration);

        SetFlash(0f);
        m_FlashRoutine = null;
    }

    private void SetFlash(float intensity)
    {
        if (m_RendererColors == null)
            return;

        foreach (RendererColorInfo info in m_RendererColors)
        {
            if (info.Renderer == null)
                continue;

            info.Renderer.GetPropertyBlock(
                m_PropertyBlock,
                info.MaterialIndex
            );

            Color result = Color.Lerp(
                info.OriginalColor,
                m_FlashColor,
                intensity
            );

            m_PropertyBlock.SetColor(
                info.ColorPropertyId,
                result
            );

            info.Renderer.SetPropertyBlock(
                m_PropertyBlock,
                info.MaterialIndex
            );
        }
    }

    private void OnDisable()
    {
        if (m_FlashRoutine != null)
        {
            StopCoroutine(m_FlashRoutine);
            m_FlashRoutine = null;
        }

        SetFlash(0f);
    }
}
