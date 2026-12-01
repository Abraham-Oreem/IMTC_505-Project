using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class BookPortalTransition : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform book;
    [SerializeField] private Transform head;
    [SerializeField] private Transform rig;
    [SerializeField] private Material portalMaterial;
    [SerializeField] private Material glowMaterial;

    [Header("Destination")]
    [SerializeField] private string sceneName = "CoutyardMain";
    [SerializeField] private float destinationRigYaw = 84.1f;

    [Header("Player Return")]
    [SerializeField] private float returnDuration = 1.6f;

    [Header("Book Rise")]
    [SerializeField] private float riseHeight = 0.35f;
    [SerializeField] private float riseDuration = 1.6f;
    [SerializeField] private float tiltTowardPlayer = 35f;
    [SerializeField] private float bobAmplitude = 0.015f;
    [SerializeField] private float bobSpeed = 2.5f;
    [SerializeField] private float shakePositionAmount = 0.008f;
    [SerializeField] private float shakeRotationAmount = 1.5f;
    [SerializeField] private float shakeSpeed = 35f;

    [Header("Particles")]
    [SerializeField] private GameObject[] riseEffects;
    [SerializeField] private GameObject[] portalOpenEffects;
    [SerializeField] private float effectScale = 0.3f;
    [SerializeField] private float effectLifetime = 10f;

    [Header("Portal")]
    [SerializeField] private float openRadius = 0.22f;
    [SerializeField] private float openDuration = 0.7f;
    [SerializeField] private float holdDuration = 0.8f;
    [SerializeField] private float expandDuration = 1.8f;
    [SerializeField] private float glowScale = 1.12f;
    [SerializeField] private float insideMargin = 0.08f;
    [SerializeField] private float insideHoldTime = 0.4f;

    [Header("Haptics")]
    [SerializeField] private float openHapticStrength = 0.7f;
    [SerializeField] private float insideHapticStrength = 1f;

    public bool IsRunning { get; private set; }

    private static readonly int SkyRotationId = Shader.PropertyToID("_SkyRotation");
    private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
    private static readonly int ZTestId = Shader.PropertyToID("_ZTest");
    private static readonly int RimStrengthId = Shader.PropertyToID("_RimStrength");

    private float baseRimStrength;
    private float departureYaw;
    private Vector3 initialRigPosition;
    private float initialRigYaw;

    private Material portalInstance;
    private Material glowInstance;
    private Transform portal;
    private Transform glow;
    private Transform effectAnchor;
    private Vector3 bookRestPosition;
    private Quaternion bookRestRotation;
    private Vector3 bookRisenPosition;
    private Quaternion bookRisenRotation;
    private float bobTime;

    private void Awake()
    {
        if (rig == null) return;
        initialRigPosition = rig.position;
        initialRigYaw = rig.eulerAngles.y;
    }

    public bool Begin()
    {
        if (!Application.isPlaying || IsRunning || book == null || head == null) return false;
        StartCoroutine(Run());
        return true;
    }

    private IEnumerator Run()
    {
        IsRunning = true;

        if (GameManager.Instance != null && GameManager.Instance.player != null)
            GameManager.Instance.player.DisableMovement();

        AsyncOperation load = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
        load.allowSceneActivation = false;

        Vector3 bookCenter = BookCenter();
        effectAnchor = new GameObject("BookPortal_EffectAnchor").transform;
        effectAnchor.position = bookCenter;
        SpawnEffects(riseEffects, effectAnchor);
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayOneShot(SoundID.BookPortal);

        Coroutine playerReturn = StartCoroutine(ReturnPlayer());
        yield return RiseBook();
        yield return playerReturn;

        Vector3 center = BookCenter();
        departureYaw = SpawnFacing.HeadYaw(head);
        CreatePortal(center);
        SpawnEffects(portalOpenEffects, null, center);
        PulseHands(openHapticStrength, 0.12f, 2);

        float timer = 0f;
        while (timer < openDuration)
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / openDuration);
            SetPortal(center, openRadius * EaseOutBack(t), t);
            Float();
            yield return null;
        }

        timer = 0f;
        while (timer < holdDuration)
        {
            timer += Time.deltaTime;
            float pulse = 1f + Mathf.Sin(timer * 9f) * 0.05f;
            SetPortal(center, openRadius * pulse, 1f);
            Float();
            yield return null;
        }

        float startRadius = openRadius;
        float targetRadius = Vector3.Distance(center, head.position) + 0.8f;
        bool inside = false;
        timer = 0f;
        while (!inside)
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / expandDuration);
            float radius = Mathf.Lerp(startRadius, targetRadius, t * t * t);
            SetPortal(center, radius, 1f);
            FadeEdge(1f - t);
            Float();

            inside = Vector3.Distance(head.position, center) < radius - insideMargin;
            if (t >= 1f && !inside)
                targetRadius = Vector3.Distance(center, head.position) + 0.8f + radius;

            yield return null;
        }

        portalInstance.SetFloat(ZTestId, (float)UnityEngine.Rendering.CompareFunction.Always);
        if (glow != null) glow.gameObject.SetActive(false);
        PulseHands(insideHapticStrength, 0.2f, 1);

        timer = 0f;
        while (timer < insideHoldTime)
        {
            timer += Time.deltaTime;
            UpdateSkyRotation();
            yield return null;
        }

        while (load.progress < 0.9f)
        {
            UpdateSkyRotation();
            yield return null;
        }

        foreach (PlayerLocomotion locomotion in FindObjectsByType<PlayerLocomotion>())
            locomotion.enabled = false;

        if (GameManager.Instance != null)
        {
            Destroy(GameManager.Instance.gameObject);
            yield return null;
        }

        load.allowSceneActivation = true;
    }

    private IEnumerator ReturnPlayer()
    {
        if (rig == null) yield break;

        Vector3 startRig = rig.position;
        Quaternion startRotation = rig.rotation;
        Vector3 startHead = head.position;
        startHead.y = startRig.y;
        Vector3 rigOffset = startRig - startHead;
        float turn = Mathf.DeltaAngle(SpawnFacing.HeadYaw(head), initialRigYaw);

        PlayerLocomotion player = GameManager.Instance != null ? GameManager.Instance.player : null;
        if (player != null) player.ShowVignette();

        float timer = 0f;
        while (timer < returnDuration)
        {
            timer += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, timer / returnDuration);

            Quaternion turned = Quaternion.AngleAxis(turn * t, Vector3.up);
            Vector3 pivot = Vector3.Lerp(startHead, initialRigPosition, t);
            rig.SetPositionAndRotation(pivot + turned * rigOffset, turned * startRotation);

            yield return null;
        }

        if (player != null) player.HideVignette();
    }

    private IEnumerator RiseBook()
    {
        bookRestPosition = book.position;
        bookRestRotation = book.rotation;
        bookRisenPosition = bookRestPosition + Vector3.up * riseHeight;

        Vector3 viewer = rig != null ? initialRigPosition : head.position;
        Vector3 toHead = viewer - bookRisenPosition;
        toHead.y = 0f;

        Vector3 axis = toHead.sqrMagnitude > 0.0001f
            ? Vector3.Cross(Vector3.up, toHead.normalized)
            : Vector3.right;

        bookRisenRotation = Quaternion.AngleAxis(tiltTowardPlayer, axis) * bookRestRotation;

        float timer = 0f;

        while (timer < riseDuration)
        {
            timer += Time.deltaTime;

            float t = Mathf.Clamp01(timer / riseDuration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            Vector3 basePosition = Vector3.Lerp(bookRestPosition, bookRisenPosition, smoothT);
            Quaternion baseRotation = Quaternion.Slerp(bookRestRotation, bookRisenRotation, smoothT);

            float shakeFade = Mathf.Sin(t * Mathf.PI);

            float shakeX = Mathf.Sin(timer * shakeSpeed) * shakePositionAmount * shakeFade;
            float shakeY = Mathf.Sin(timer * shakeSpeed * 1.3f) * shakePositionAmount * shakeFade;
            float shakeZ = Mathf.Cos(timer * shakeSpeed * 0.8f) * shakePositionAmount * shakeFade;

            Vector3 shakeOffset = new Vector3(shakeX, shakeY, shakeZ);

            float rotX = Mathf.Sin(timer * shakeSpeed) * shakeRotationAmount * shakeFade;
            float rotY = Mathf.Cos(timer * shakeSpeed * 1.2f) * shakeRotationAmount * shakeFade;
            float rotZ = Mathf.Sin(timer * shakeSpeed * 0.9f) * shakeRotationAmount * shakeFade;

            Quaternion shakeRotation = Quaternion.Euler(rotX, rotY, rotZ);

            book.SetPositionAndRotation(
                basePosition + shakeOffset,
                baseRotation * shakeRotation
            );

            if (effectAnchor != null)
                effectAnchor.position = BookCenter();

            yield return null;
        }

        book.SetPositionAndRotation(bookRisenPosition, bookRisenRotation);
    }

    private void Float()
    {
        bobTime += Time.deltaTime;
        float bob = Mathf.Sin(bobTime * bobSpeed) * bobAmplitude;
        float wobble = Mathf.Sin(bobTime * bobSpeed * 0.7f) * 2f;
        book.SetPositionAndRotation(
            bookRisenPosition + Vector3.up * bob,
            Quaternion.AngleAxis(wobble, Vector3.up) * bookRisenRotation);
        if (effectAnchor != null) effectAnchor.position = BookCenter();
    }

    private Vector3 BookCenter()
    {
        Renderer[] renderers = book.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return book.position;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);
        return bounds.center;
    }

    private void CreatePortal(Vector3 center)
    {
        portalInstance = new Material(portalMaterial);
        portalInstance.SetFloat(ZTestId, (float)UnityEngine.Rendering.CompareFunction.LessEqual);
        baseRimStrength = portalInstance.GetFloat(RimStrengthId);
        portal = CreateSphere("BookPortal_Sky", portalInstance);

        if (glowMaterial != null)
        {
            glowInstance = new Material(glowMaterial);
            glow = CreateSphere("BookPortal_Glow", glowInstance);
        }

        SetPortal(center, 0f, 0f);
    }

    private static Transform CreateSphere(string name, Material material)
    {
        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = name;
        Destroy(sphere.GetComponent<Collider>());
        MeshRenderer renderer = sphere.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return sphere.transform;
    }

    private void SetPortal(Vector3 center, float radius, float alpha)
    {
        UpdateSkyRotation();

        float diameter = Mathf.Max(0.0001f, radius * 2f);
        portal.position = center;
        portal.localScale = Vector3.one * diameter;
        portalInstance.SetFloat(AlphaId, alpha);

        if (glow != null)
        {
            glow.position = center;
            glow.localScale = Vector3.one * diameter * glowScale;
            glowInstance.SetFloat(AlphaId, alpha);
        }
    }

    private void FadeEdge(float amount)
    {
        float k = Mathf.Clamp01(amount);
        portalInstance.SetFloat(RimStrengthId, baseRimStrength * k);
        if (glowInstance != null) glowInstance.SetFloat(AlphaId, k);
    }

    private void UpdateSkyRotation()
    {
        if (portalInstance == null) return;

        Quaternion rotation = Quaternion.Euler(0f, destinationRigYaw - departureYaw, 0f);
        portalInstance.SetMatrix(SkyRotationId, Matrix4x4.Rotate(rotation));
    }

    private void SpawnEffects(GameObject[] prefabs, Transform parent, Vector3? position = null)
    {
        if (prefabs == null) return;

        foreach (GameObject prefab in prefabs)
        {
            if (prefab == null) continue;

            Vector3 at = position ?? (parent != null ? parent.position : BookCenter());
            GameObject effect = Instantiate(prefab, at, Quaternion.identity, parent);
            effect.transform.localScale = prefab.transform.localScale * effectScale;

            foreach (ParticleSystem ps in effect.GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystem.MainModule main = ps.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                ps.Play(true);
            }

            Destroy(effect, effectLifetime);
        }
    }

    private static void PulseHands(float amplitude, float duration, int count)
    {
        foreach (HandInteractor hand in FindObjectsByType<HandInteractor>())
            hand.SendHapticPattern(amplitude, duration, count, 0.06f);
    }

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
    }

    private void OnDestroy()
    {
        if (portalInstance != null) Destroy(portalInstance);
        if (glowInstance != null) Destroy(glowInstance);
    }
}
