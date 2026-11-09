using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>武器资源自带的装备表现；只在显式绑定角色后创建收纳挂点与剑鞘。</summary>
[DisallowMultipleComponent]
public sealed class EquippedWeaponView : MonoBehaviour
{
    public GameObject SheathPrefab;
    public Vector3 StoredPosition;
    public Quaternion StoredRotation = Quaternion.identity;

    private Transform handSocket;
    private Transform storedSocket;
    private GameObject sheath;

    public Transform Weapon => transform;
    public Transform StoredSocket => storedSocket;

    public void Bind(Transform hand, Transform storedParent)
    {
        if (hand == null || storedParent == null)
            throw new InvalidOperationException("装备武器需要角色的手部和收纳骨骼挂点。");
        if (storedSocket != null)
            throw new InvalidOperationException("武器表现已经绑定角色。");

        handSocket = hand;
        storedSocket = new GameObject("EquipmentStored").transform;
        storedSocket.SetParent(storedParent, false);
        storedSocket.SetLocalPositionAndRotation(StoredPosition, StoredRotation);
        if (SheathPrefab != null)
        {
            sheath = Instantiate(SheathPrefab, storedSocket, false);
            sheath.name = "EquipmentSheath";
            sheath.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            sheath.transform.localScale = Vector3.one;
        }
        SetDrawn(false);
        gameObject.SetActive(true);
    }

    public void SetDrawn(bool drawn)
    {
        Transform target = drawn ? handSocket : storedSocket;
        if (transform.parent == target) return;
        transform.SetParent(target, false);
        transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        transform.localScale = Vector3.one;
    }

    /// <summary>按骨骼相对路径将当前唯一装备复制到相同角色层级，供死亡姿态复制使用。</summary>
    public EquippedWeaponView CopyTo(Transform sourceRoot, Transform targetRoot)
    {
        Transform hand = targetRoot.Find(RelativePath(sourceRoot, handSocket));
        Transform storedParent = targetRoot.Find(RelativePath(sourceRoot, storedSocket.parent));
        var copy = Instantiate(this);
        copy.name = name;
        copy.StoredPosition = storedSocket.localPosition;
        copy.StoredRotation = storedSocket.localRotation;
        try
        {
            copy.Bind(hand, storedParent);
            copy.SetDrawn(transform.parent == handSocket);
            return copy;
        }
        catch
        {
            copy.Release();
            throw;
        }
    }

    public void Release()
    {
        // 收起时模型位于偏移节点下；先拆开，使两个资源都只有一个显式销毁入口。
        if (storedSocket != null && transform.IsChildOf(storedSocket)) transform.SetParent(null, true);
        ReleaseStored();
        ReleaseObject(gameObject);
    }

    private void ReleaseStored()
    {
        GameObject stored = storedSocket != null ? storedSocket.gameObject : null;
        storedSocket = null;
        handSocket = null;
        if (stored != null) ReleaseObject(stored);
        else if (sheath != null) ReleaseObject(sheath);
        sheath = null;
    }

    private static string RelativePath(Transform root, Transform value)
    {
        if (value == null || !value.IsChildOf(root))
            throw new InvalidOperationException("装备挂点不属于源角色层级。");
        var path = new Stack<string>();
        for (Transform current = value; current != root; current = current.parent) path.Push(current.name);
        return string.Join("/", path);
    }

    private static void ReleaseObject(GameObject value)
    {
        value.SetActive(false);
        if (Application.isPlaying) Destroy(value);
        else DestroyImmediate(value);
    }
}
