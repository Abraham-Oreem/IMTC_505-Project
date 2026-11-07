using UnityEngine;

public class WorldReveal : MonoBehaviour
{
    [Header("Who is the centre of the bubble?")]
    public Transform player;              

    [Header("Bubble size")]
    public float startRadius = 1.5f;      
    public float maxRadius = 1000f;       

    [Header("Timing")]
    public float duration = 8f;           
    public AnimationCurve speedCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    float timer = 0f;

    void Update()
    {
        timer += Time.deltaTime;

        float t = Mathf.Clamp01(timer / duration);

        float curved = speedCurve.Evaluate(t);

        float radius = Mathf.Lerp(startRadius, maxRadius, curved);

        Shader.SetGlobalFloat("_RevealRadius", radius);
        Shader.SetGlobalVector("_RevealCenter", player.position);
    }
}