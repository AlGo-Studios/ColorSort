using UnityEngine;

[RequireComponent(typeof(ParticleSystem))]
public class WinConfetti : MonoBehaviour
{
    private const int MaxParticles = 64;
    private const int ColorCount = 4;
    private const int DefaultSortingOrder = 10;
    private const string DefaultSortingLayerName = "Default";
    private const string ExpectedShaderName = "Universal Render Pipeline/2D/Sprite-Unlit-Default";

    private const float MinStartLifetime = 0.55f;
    private const float MaxStartLifetime = 0.75f;
    private const float MinStartSize = 0.12f;
    private const float MaxStartSize = 0.22f;
    private const float GravityAcceleration = -9.5f;
    private const float MaxAngularVelocityRad = 3.5f;

    [SerializeField] private Sprite _shapeSprite;
    [SerializeField] private int _perColor = 10;

    private ParticleSystem _ps;
    private ParticleSystemRenderer _renderer;
    private ParticleSystem.EmitParams _emitParams;
    private Vector3 _tempPos;
    private Vector3 _tempVel;
    private bool _initialized;
    private bool _missingMaterialWarned;

    private void Awake()
    {
        EnsureInitialized();
    }

    private void OnDisable()
    {
        Clear();
    }

    // localCenter/localSize: WinConfetti'nin local uzayinda (= GridParent uzayi, hucre birimi).
    // c0..c3: level'in 4 kose rengi.
    public void Burst(Vector3 localCenter, Vector2 localSize, Color c0, Color c1, Color c2, Color c3)
    {
        if (!isActiveAndEnabled)
        {
            return;
        }

        EnsureInitialized();

        if (_ps == null || _renderer == null)
        {
            return;
        }

        if (_renderer.sharedMaterial == null)
        {
            if (!_missingMaterialWarned)
            {
                _missingMaterialWarned = true;
                Debug.LogWarning("WinConfetti: ParticleSystemRenderer materyali atanmamis.", this);
            }
            return;
        }

        int perColor = Mathf.Clamp(_perColor, 0, MaxParticles / ColorCount);
        if (perColor <= 0)
        {
            return;
        }

        float halfWidth = localSize.x * 0.5f;
        float halfHeight = localSize.y * 0.5f;
        float spawnHalfWidth = halfWidth * 0.85f;
        float spawnMaxY = halfHeight * 0.9f;
        float horizontalScale = Mathf.Clamp(localSize.x * 0.22f, 0.6f, 1.0f);

        for (int colorIndex = 0; colorIndex < ColorCount; colorIndex++)
        {
            Color baseColor = GetCornerColor(colorIndex, c0, c1, c2, c3);
            for (int i = 0; i < perColor; i++)
            {
                float offsetX = Random.Range(-spawnHalfWidth, spawnHalfWidth);
                float offsetY = Random.Range(0f, spawnMaxY);

                _tempPos.x = localCenter.x + offsetX;
                _tempPos.y = localCenter.y + offsetY;
                _tempPos.z = localCenter.z;

                float normalizedX = halfWidth > 0.001f ? offsetX / halfWidth : 0f;
                _tempVel.x = (normalizedX * Random.Range(0.7f, 1.5f) + Random.Range(-0.4f, 0.4f)) * horizontalScale;
                _tempVel.y = Random.Range(2.2f, 3.6f);
                _tempVel.z = 0f;

                _emitParams.position = _tempPos;
                _emitParams.velocity = _tempVel;
                _emitParams.startColor = ApplyBrightnessJitter(baseColor);
                _emitParams.startSize = Random.Range(MinStartSize, MaxStartSize);
                _emitParams.rotation = Random.Range(0f, 360f);

                _ps.Emit(_emitParams, 1);
            }
        }
    }

    // Aktif tum parcaciklari hemen siler, sistemi durdurur.
    public void Clear()
    {
        if (_ps == null)
        {
            return;
        }

        _ps.Clear(true);
        _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void EnsureInitialized()
    {
        if (_initialized)
        {
            return;
        }

        _ps = GetComponent<ParticleSystem>();
        _renderer = GetComponent<ParticleSystemRenderer>();
        if (_ps != null)
        {
            ConfigureParticleSystem();
        }
        ConfigureRenderer();
        ValidateSetup();
        _initialized = true;
    }

    private void ConfigureParticleSystem()
    {
        _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = _ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = MaxParticles;
        main.startLifetime = new ParticleSystem.MinMaxCurve(MinStartLifetime, MaxStartLifetime);
        main.startSize = new ParticleSystem.MinMaxCurve(MinStartSize, MaxStartSize);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startSpeed = 0f;
        main.gravityModifier = 0f;

        var emission = _ps.emission;
        emission.enabled = false;

        var shape = _ps.shape;
        shape.enabled = false;

        // Yercekimi dunya birimi yerine local hucre biriminde uygulanir.
        var force = _ps.forceOverLifetime;
        force.enabled = true;
        force.space = ParticleSystemSimulationSpace.Local;
        force.x = new ParticleSystem.MinMaxCurve(0f);
        force.y = new ParticleSystem.MinMaxCurve(GravityAcceleration);
        force.z = new ParticleSystem.MinMaxCurve(0f);

        var rotation = _ps.rotationOverLifetime;
        rotation.enabled = true;
        rotation.separateAxes = false;
        rotation.z = new ParticleSystem.MinMaxCurve(-MaxAngularVelocityRad, MaxAngularVelocityRad);

        // Renk tonu EmitParams'tan gelir; gradyan yalnizca son %30'da alfayi kapatir.
        var colorOverLifetime = _ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        var alphaGradient = new Gradient();
        alphaGradient.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(1f, 0.7f),
                new GradientAlphaKey(0f, 1f)
            });
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(alphaGradient);

        var textureSheet = _ps.textureSheetAnimation;
        if (_shapeSprite != null)
        {
            textureSheet.enabled = true;
            textureSheet.mode = ParticleSystemAnimationMode.Sprites;
            textureSheet.timeMode = ParticleSystemAnimationTimeMode.Lifetime;
            textureSheet.numTilesX = 1;
            textureSheet.numTilesY = 1;
            textureSheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            textureSheet.startFrame = new ParticleSystem.MinMaxCurve(0f);
            while (textureSheet.spriteCount > 0)
            {
                textureSheet.RemoveSprite(0);
            }
            textureSheet.AddSprite(_shapeSprite);
        }
        else
        {
            textureSheet.enabled = false;
        }
    }

    private void ConfigureRenderer()
    {
        if (_renderer == null)
        {
            return;
        }

        _renderer.renderMode = ParticleSystemRenderMode.Billboard;
        _renderer.sortingLayerID = SortingLayer.NameToID(DefaultSortingLayerName);
        _renderer.sortingOrder = DefaultSortingOrder;
    }

    private void ValidateSetup()
    {
        if (_renderer != null)
        {
            Material mat = _renderer.sharedMaterial;
            if (mat == null)
            {
                if (!_missingMaterialWarned)
                {
                    _missingMaterialWarned = true;
                    Debug.LogWarning("WinConfetti: ParticleSystemRenderer materyali atanmamis.", this);
                }
            }
            else if (mat.shader == null || mat.shader.name != ExpectedShaderName)
            {
                Debug.LogWarning("WinConfetti: Materyal shader'i Universal Render Pipeline/2D/Sprite-Unlit-Default degil.", this);
            }
        }

        if (_shapeSprite == null)
        {
            Debug.LogWarning("WinConfetti: _shapeSprite atanmamis; parcaciklar duz kare gorunur.", this);
        }
    }

    private static Color GetCornerColor(int index, Color c0, Color c1, Color c2, Color c3)
    {
        switch (index)
        {
            case 0: return c0;
            case 1: return c1;
            case 2: return c2;
            default: return c3;
        }
    }

    private static Color32 ApplyBrightnessJitter(Color baseColor)
    {
        Color.RGBToHSV(baseColor, out float h, out float s, out float v);
        v = Mathf.Clamp01(v * Random.Range(0.92f, 1.08f));
        Color varied = Color.HSVToRGB(h, s, v);
        varied.a = baseColor.a;
        return varied;
    }
}
