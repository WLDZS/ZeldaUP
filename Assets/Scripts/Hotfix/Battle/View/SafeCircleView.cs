using System;
using UnityEngine;
using Zelda.Simulation.Battle;
using Zelda.Simulation.Math;
using Zelda.Simulation.Snapshots;

internal sealed class SafeCircleView : IDisposable
{
    private readonly LineRenderer currentCircle, nextCircle;

    public SafeCircleView(Transform parent, Material material, float width)
    {
        currentCircle = CreateRing("SafeCircle", new Color(.56f, .95f, .86f, .95f), parent, material, width);
        nextCircle = CreateRing("NextCircle", new Color(.92f, .98f, .95f, .4f), parent, material, width);
    }

    public void Update(WorldSnapshot snapshot, BattleCircleState circle)
    {
        if (snapshot == null || (snapshot.Match.Phase != BattleMatchPhase.Countdown
            && snapshot.Match.Phase != BattleMatchPhase.Active))
        {
            Hide();
            return;
        }

        var center = new Vector3(Fix64.FromRaw(snapshot.Match.Config.CenterXRaw).ToFloat(), .04f,
            Fix64.FromRaw(snapshot.Match.Config.CenterZRaw).ToFloat());
        SetRing(currentCircle, center, circle.Radius.ToFloat(), !circle.IsVanished);
        SetRing(nextCircle, center + Vector3.up * .005f, circle.NextRadius.ToFloat(),
            !circle.IsVanished && circle.NextRadius < circle.Radius);
    }

    public void Hide()
    {
        if (currentCircle != null) currentCircle.enabled = false;
        if (nextCircle != null) nextCircle.enabled = false;
    }

    public void Dispose()
    {
        if (currentCircle != null) ThrownItemEffects.DestroyObject(currentCircle.gameObject);
        if (nextCircle != null) ThrownItemEffects.DestroyObject(nextCircle.gameObject);
    }

    private static LineRenderer CreateRing(string name, Color color, Transform parent, Material material, float width)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = material;
        line.useWorldSpace = true;
        line.loop = true;
        line.positionCount = 96;
        line.widthMultiplier = width;
        line.startColor = line.endColor = color;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.enabled = false;
        return line;
    }

    private static void SetRing(LineRenderer line, Vector3 center, float radius, bool visible)
    {
        if (line == null) return;
        line.enabled = visible && radius > 0f;
        if (!line.enabled) return;
        for (int i = 0; i < line.positionCount; i++)
        {
            float angle = i * (Mathf.PI * 2f / line.positionCount);
            line.SetPosition(i, center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
        }
    }
}
