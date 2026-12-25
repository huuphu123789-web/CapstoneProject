using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tự động kích hoạt Ragdoll vật lý chân thực cho mọi NPC Humanoid ngay khi bị 2 lính gác Execute:
/// - Không cần gắn Ragdoll Wizard thủ công trên từng Prefab (chạy tự động cho toàn bộ 49 NPC!).
/// - Nếu Prefab đã có sẵn Ragdoll (CharacterJoint), tự động dùng luôn Ragdoll có sẵn.
/// - Khớp xương dùng CharacterJoint + enableProjection + Continuous collision để ngã mềm tự nhiên, không xuyên đất, không văng nổ.
/// </summary>
public static class NPCRagdollHelper
{
    /// <summary>
    /// Kích hoạt Ragdoll cho NPC và tác động lực đạn nhẹ vào đầu/ngực.
    /// Trả về true nếu kích hoạt Ragdoll thành công (false nếu NPC không có bộ xương Humanoid để fallback).
    /// </summary>
    public static bool ActivateRagdoll(GameObject npcRoot, Vector3 bulletDirection, float impactForce = 18f)
    {
        if (npcRoot == null) return false;

        Animator anim = npcRoot.GetComponentInChildren<Animator>();

        // 1. Tắt các Collider bao ngoài ở root để không cản trở xương Ragdoll ngã xuống đất
        Collider[] rootCols = npcRoot.GetComponents<Collider>();
        for (int i = 0; i < rootCols.Length; i++)
        {
            if (rootCols[i] != null) rootCols[i].enabled = false;
        }
        Rigidbody rootRb = npcRoot.GetComponent<Rigidbody>();
        if (rootRb != null)
        {
            rootRb.isKinematic = true;
            rootRb.useGravity = false;
        }

        // 2. Nếu Prefab đã được gắn sẵn Ragdoll (có CharacterJoint) -> bật vật lý lên dùng luôn!
        CharacterJoint[] existingJoints = npcRoot.GetComponentsInChildren<CharacterJoint>(true);
        if (existingJoints != null && existingJoints.Length >= 3)
        {
            if (anim != null) anim.enabled = false;
            Rigidbody[] rbs = npcRoot.GetComponentsInChildren<Rigidbody>(true);
            Rigidbody chestOrHead = null;
            for (int i = 0; i < rbs.Length; i++)
            {
                if (rbs[i] == null || rbs[i].gameObject == npcRoot) continue;
                rbs[i].isKinematic = false;
                rbs[i].useGravity = true;
                rbs[i].collisionDetectionMode = CollisionDetectionMode.Continuous;
                Collider c = rbs[i].GetComponent<Collider>();
                if (c != null) c.enabled = true;

                string n = rbs[i].name.ToLowerInvariant();
                if (chestOrHead == null && (n.Contains("head") || n.Contains("chest") || n.Contains("spine")))
                    chestOrHead = rbs[i];
            }

            if (chestOrHead != null && bulletDirection.sqrMagnitude > 0.001f)
            {
                chestOrHead.AddForce(bulletDirection.normalized * impactForce, ForceMode.Impulse);
            }
            return true;
        }

        // 3. Tự động dò các xương Humanoid chính từ Animator (hoặc theo tên xương chuẩn Mixamo / Biped)
        Transform hips = FindBone(anim, npcRoot.transform, HumanBodyBones.Hips, "hips", "pelvis", "bip001");
        Transform spine = FindBone(anim, npcRoot.transform, HumanBodyBones.Chest, "spine2", "spine1", "chest", "spine");
        if (spine == null) spine = FindBone(anim, npcRoot.transform, HumanBodyBones.Spine, "spine");
        Transform head = FindBone(anim, npcRoot.transform, HumanBodyBones.Head, "head");

        Transform lThigh = FindBone(anim, npcRoot.transform, HumanBodyBones.LeftUpperLeg, "leftupleg", "l thigh", "thigh_l");
        Transform lShin = FindBone(anim, npcRoot.transform, HumanBodyBones.LeftLowerLeg, "leftleg", "l calf", "calf_l", "shin_l");
        Transform rThigh = FindBone(anim, npcRoot.transform, HumanBodyBones.RightUpperLeg, "rightupleg", "r thigh", "thigh_r");
        Transform rShin = FindBone(anim, npcRoot.transform, HumanBodyBones.RightLowerLeg, "rightleg", "r calf", "calf_r", "shin_r");

        Transform lUpperArm = FindBone(anim, npcRoot.transform, HumanBodyBones.LeftUpperArm, "leftarm", "l upperarm", "upperarm_l");
        Transform lForeArm = FindBone(anim, npcRoot.transform, HumanBodyBones.LeftLowerArm, "leftforearm", "l forearm", "forearm_l");
        Transform rUpperArm = FindBone(anim, npcRoot.transform, HumanBodyBones.RightUpperArm, "rightarm", "r upperarm", "upperarm_r");
        Transform rForeArm = FindBone(anim, npcRoot.transform, HumanBodyBones.RightLowerArm, "rightforearm", "r forearm", "forearm_r");

        // Cần tối thiểu Hips + (Spine hoặc Head) để dựng Ragdoll
        if (hips == null || (spine == null && head == null))
        {
            return false;
        }

        if (anim != null) anim.enabled = false;

        List<Collider> ragdollColliders = new List<Collider>(12);

        // Hips (gốc cơ thể)
        Rigidbody hipsRb = SetupBonePhysics(hips, mass: 16f, radius: 0.14f, length: 0.22f, isBox: true, ragdollColliders);

        // Spine / Chest
        Rigidbody spineRb = hipsRb;
        if (spine != null && spine != hips)
        {
            spineRb = SetupBonePhysics(spine, mass: 14f, radius: 0.15f, length: 0.30f, isBox: true, ragdollColliders);
            AddJoint(spine.gameObject, hipsRb, lowTwist: -20f, highTwist: 20f, swing1: 25f, swing2: 20f);
        }

        // Head
        Rigidbody headRb = null;
        if (head != null && head != spine)
        {
            headRb = SetupBonePhysics(head, mass: 4.5f, radius: 0.11f, length: 0.18f, isSphere: true, ragdollColliders: ragdollColliders);
            AddJoint(head.gameObject, spineRb, lowTwist: -30f, highTwist: 30f, swing1: 30f, swing2: 25f);
        }

        // Chân trái & phải
        SetupLimbChain(lThigh, lShin, hipsRb, 7.5f, 4.0f, 0.085f, 0.065f, ragdollColliders);
        SetupLimbChain(rThigh, rShin, hipsRb, 7.5f, 4.0f, 0.085f, 0.065f, ragdollColliders);

        // Tay trái & phải
        SetupLimbChain(lUpperArm, lForeArm, spineRb, 3.0f, 2.0f, 0.06f, 0.05f, ragdollColliders);
        SetupLimbChain(rUpperArm, rForeArm, spineRb, 3.0f, 2.0f, 0.06f, 0.05f, ragdollColliders);

        // Bỏ va chạm nội bộ giữa các xương cùng 1 NPC để cơ thể không tự đẩy nổ tung
        for (int i = 0; i < ragdollColliders.Count; i++)
        {
            for (int j = i + 1; j < ragdollColliders.Count; j++)
            {
                if (ragdollColliders[i] != null && ragdollColliders[j] != null)
                {
                    Physics.IgnoreCollision(ragdollColliders[i], ragdollColliders[j], true);
                }
            }
        }

        // Tác động lực đạn vào đầu & ngực để NPC ngã gục tự nhiên theo hướng bị bắn
        Vector3 dir = bulletDirection.sqrMagnitude > 0.001f
            ? bulletDirection.normalized
            : (-npcRoot.transform.forward);
        dir.y = Mathf.Clamp(dir.y, -0.15f, 0.25f);
        dir.Normalize();

        if (headRb != null)
        {
            headRb.AddForce(dir * (impactForce * 0.85f) + Vector3.up * 1.5f, ForceMode.Impulse);
        }
        if (spineRb != null)
        {
            spineRb.AddForce(dir * impactForce, ForceMode.Impulse);
        }

        return true;
    }

    private static void SetupLimbChain(
        Transform upper, Transform lower, Rigidbody parentRb,
        float upperMass, float lowerMass, float upperRadius, float lowerRadius,
        List<Collider> cols)
    {
        if (upper == null || parentRb == null) return;

        float upperLen = (lower != null) ? Mathf.Clamp(Vector3.Distance(upper.position, lower.position) * 0.85f, 0.16f, 0.45f) : 0.30f;
        Rigidbody upperRb = SetupBonePhysics(upper, upperMass, upperRadius, upperLen, isBox: false, ragdollColliders: cols, childTarget: lower);
        AddJoint(upper.gameObject, parentRb, lowTwist: -35f, highTwist: 45f, swing1: 55f, swing2: 45f);

        if (lower != null)
        {
            Transform endHint = lower.childCount > 0 ? lower.GetChild(0) : null;
            float lowerLen = (endHint != null) ? Mathf.Clamp(Vector3.Distance(lower.position, endHint.position) * 0.85f, 0.16f, 0.42f) : 0.28f;
            SetupBonePhysics(lower, lowerMass, lowerRadius, lowerLen, isBox: false, ragdollColliders: cols, childTarget: endHint);
            AddJoint(lower.gameObject, upperRb, lowTwist: -15f, highTwist: 80f, swing1: 20f, swing2: 15f);
        }
    }

    private static Rigidbody SetupBonePhysics(
        Transform bone, float mass, float radius, float length,
        bool isBox = false, List<Collider> ragdollColliders = null,
        bool isSphere = false, Transform childTarget = null)
    {
        Rigidbody rb = bone.GetComponent<Rigidbody>();
        if (rb == null) rb = bone.gameObject.AddComponent<Rigidbody>();
        rb.mass = mass;
        rb.linearDamping = 0.25f;
        rb.angularDamping = 0.85f;
        rb.useGravity = true;
        rb.isKinematic = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

        Collider col = bone.GetComponent<Collider>();
        if (col == null)
        {
            if (isSphere)
            {
                SphereCollider sc = bone.gameObject.AddComponent<SphereCollider>();
                sc.radius = radius;
                sc.center = new Vector3(0f, radius * 0.5f, 0f);
                col = sc;
            }
            else if (isBox)
            {
                BoxCollider bc = bone.gameObject.AddComponent<BoxCollider>();
                bc.size = new Vector3(radius * 2.1f, length, radius * 1.4f);
                bc.center = Vector3.zero;
                col = bc;
            }
            else
            {
                CapsuleCollider cc = bone.gameObject.AddComponent<CapsuleCollider>();
                cc.radius = radius;
                cc.height = Mathf.Max(length, radius * 2.1f);
                // Căn trục Capsule theo hướng xương con nếu có
                if (childTarget != null)
                {
                    Vector3 localDir = bone.InverseTransformPoint(childTarget.position);
                    float ax = Mathf.Abs(localDir.x);
                    float ay = Mathf.Abs(localDir.y);
                    float az = Mathf.Abs(localDir.z);
                    if (ax >= ay && ax >= az) cc.direction = 0;
                    else if (ay >= ax && ay >= az) cc.direction = 1;
                    else cc.direction = 2;
                    cc.center = localDir * 0.5f;
                }
                else
                {
                    cc.direction = 1;
                    cc.center = new Vector3(0f, length * 0.45f, 0f);
                }
                col = cc;
            }
        }
        else
        {
            col.enabled = true;
        }

        if (ragdollColliders != null && col != null)
        {
            ragdollColliders.Add(col);
        }
        return rb;
    }

    private static void AddJoint(GameObject boneObj, Rigidbody connectedBody, float lowTwist, float highTwist, float swing1, float swing2)
    {
        if (boneObj == null || connectedBody == null) return;
        CharacterJoint cj = boneObj.GetComponent<CharacterJoint>();
        if (cj == null) cj = boneObj.AddComponent<CharacterJoint>();
        cj.connectedBody = connectedBody;
        cj.enableProjection = true;
        cj.projectionDistance = 0.08f;
        cj.projectionAngle = 15f;

        SoftJointLimit low = new SoftJointLimit { limit = lowTwist };
        SoftJointLimit high = new SoftJointLimit { limit = highTwist };
        SoftJointLimit s1 = new SoftJointLimit { limit = swing1 };
        SoftJointLimit s2 = new SoftJointLimit { limit = swing2 };
        cj.lowTwistLimit = low;
        cj.highTwistLimit = high;
        cj.swing1Limit = s1;
        cj.swing2Limit = s2;
    }

    private static Transform FindBone(Animator anim, Transform root, HumanBodyBones boneType, params string[] nameHints)
    {
        if (anim != null && anim.isHuman)
        {
            Transform t = anim.GetBoneTransform(boneType);
            if (t != null) return t;
        }

        if (root == null || nameHints == null || nameHints.Length == 0) return null;
        Transform[] all = root.GetComponentsInChildren<Transform>(true);
        for (int h = 0; h < nameHints.Length; h++)
        {
            string hint = nameHints[h];
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name.ToLowerInvariant().Contains(hint))
                {
                    return all[i];
                }
            }
        }
        return null;
    }
}
