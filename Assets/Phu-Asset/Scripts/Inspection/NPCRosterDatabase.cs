using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kho NPC dùng chung cho toàn bộ các Night (Night 1, Night 2, Night 3...).
/// Tạo bằng cách chuột phải trong Project -> Create -> Border Anomaly -> NPC Roster Database.
/// </summary>
[CreateAssetMenu(fileName = "NPCRosterDatabase", menuName = "Border Anomaly/NPC Roster Database", order = 1)]
public class NPCRosterDatabase : ScriptableObject
{
    [Header("=== KHO NPC NGƯỜI THƯỜNG (NORMAL POOL) ===")]
    [Tooltip("Danh sách tất cả NPC người thường (có thể kéo Prefab + ảnh CCCD + Surrender Confirm vào đây 1 lần dùng cho mọi Night)")]
    public List<NPCInspectionProfile> normalPool = new List<NPCInspectionProfile>();

    [Header("=== KHO NPC ĐỘT BIẾN (MUTANT POOL) ===")]
    [Tooltip("Danh sách tất cả NPC đột biến (Glitch, Floating, HeadSpin, SpinningLegs, DetachedLimbs, Boomer, DogBark, Screamer, Jumper, Crawler, Cameracheck Anomaly...)")]
    public List<NPCInspectionProfile> mutantPool = new List<NPCInspectionProfile>();

    /// <summary>
    /// Tạo bản sao độc lập của một NPCInspectionProfile để không làm thay đổi dữ liệu gốc trong Asset.
    /// </summary>
    public static NPCInspectionProfile CloneProfile(NPCInspectionProfile src)
    {
        if (src == null) return null;

        NPCInspectionProfile copy = new NPCInspectionProfile
        {
            npcName = src.npcName,
            isMutant = src.isMutant,
            npcPrefab = src.npcPrefab,
            cccdTexture = src.cccdTexture,
            surrenderConfirmTexture = src.surrenderConfirmTexture,
            autoGenerateBiometrics = src.autoGenerateBiometrics,
            bodyTemperature = src.bodyTemperature,
            radiationLevel = src.radiationLevel,
            heartRateBpm = src.heartRateBpm,
            dialogueOnArrive = src.dialogueOnArrive,
            dialogueOnApproved = src.dialogueOnApproved,
            dialogueOnDenied = src.dialogueOnDenied,
            voiceArriveClip = src.voiceArriveClip,
            voiceApproveClip = src.voiceApproveClip,
            voiceDenyClip = src.voiceDenyClip
        };

        if (src.defenseDialogues != null)
        {
            copy.defenseDialogues = (string[])src.defenseDialogues.Clone();
        }

        if (src.defenseVoiceClips != null)
        {
            copy.defenseVoiceClips = (AudioClip[])src.defenseVoiceClips.Clone();
        }

        return copy;
    }

#if UNITY_EDITOR
    [ContextMenu("Tự Động Quét NPC Từ Assets/Phu-Asset/Prefabs/NPC")]
    public void AutoPopulateFromPhuAssetPrefabs()
    {
        string[] guids = UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Phu-Asset/Prefabs/NPC" });
        HashSet<GameObject> existing = new HashSet<GameObject>();

        foreach (var p in normalPool) if (p != null && p.npcPrefab != null) existing.Add(p.npcPrefab);
        foreach (var p in mutantPool) if (p != null && p.npcPrefab != null) existing.Add(p.npcPrefab);

        int addedNormal = 0;
        int addedMutant = 0;

        for (int i = 0; i < guids.Length; i++)
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
            GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null || existing.Contains(prefab)) continue;

            string lowerName = prefab.name.ToLowerInvariant();
            if (lowerName.Contains("inspectionzone")) continue;

            bool isMutant = DetermineIsMutantPrefab(prefab, path);
            NPCInspectionProfile profile = new NPCInspectionProfile
            {
                npcName = CleanDisplayName(prefab.name),
                isMutant = isMutant,
                npcPrefab = prefab
            };

            if (isMutant)
            {
                mutantPool.Add(profile);
                addedMutant++;
            }
            else
            {
                normalPool.Add(profile);
                addedNormal++;
            }
            existing.Add(prefab);
        }

        UnityEditor.EditorUtility.SetDirty(this);
        UnityEditor.AssetDatabase.SaveAssets();
        Debug.Log($"[NPCRosterDatabase] Đã tự động quét thêm {addedNormal} Normal và {addedMutant} Mutant từ Assets/Phu-Asset/Prefabs/NPC!");
    }

    private static bool DetermineIsMutantPrefab(GameObject prefab, string assetPath)
    {
        string lowerName = prefab.name.ToLowerInvariant();
        if (lowerName.Contains("-normal") || lowerName.EndsWith(" normal"))
            return false;

        // Có gắn các script hành vi đột biến
        if (prefab.GetComponentInChildren<NPCWeirdBehaviors>(true) != null ||
            prefab.GetComponentInChildren<NPCFloatingBehavior>(true) != null ||
            prefab.GetComponentInChildren<NPCExploderBehavior>(true) != null ||
            prefab.GetComponentInChildren<NPCDogBarkBehavior>(true) != null ||
            prefab.GetComponentInChildren<NPCJumperBehavior>(true) != null ||
            prefab.GetComponentInChildren<NPCScreamerBehavior>(true) != null ||
            prefab.GetComponentInChildren<NPCCrawlerBehavior>(true) != null)
        {
            return true;
        }

        // Có phần tử con thuộc Layer Anomaly (NPC Cameracheck)
        int anomalyLayer = LayerMask.NameToLayer("Anomaly");
        if (anomalyLayer >= 0)
        {
            Transform[] children = prefab.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i].gameObject.layer == anomalyLayer)
                {
                    return true;
                }
            }
        }

        // Các tên đặc trưng đột biến khác (HeadSpin, SpinningLegs, DetachedLimbs...)
        if (lowerName.Contains("headspin") || lowerName.Contains("spinning") ||
            lowerName.Contains("detached") || lowerName.Contains("glitch") ||
            lowerName.Contains("floating") || lowerName.Contains("boomer") ||
            lowerName.Contains("screamer") || lowerName.Contains("jumper") ||
            lowerName.Contains("crawler") || lowerName.Contains("dogbark") ||
            lowerName.Contains("mutant"))
        {
            return true;
        }

        return false;
    }

    private static string CleanDisplayName(string rawName)
    {
        if (string.IsNullOrEmpty(rawName)) return "Citizen";
        int dash = rawName.LastIndexOf('-');
        if (dash > 0)
        {
            string suffix = rawName.Substring(dash + 1).Trim().ToLowerInvariant();
            if (suffix == "normal" || suffix == "glitch" || suffix == "floating" ||
                suffix == "boomer" || suffix == "screamer" || suffix == "jumper" ||
                suffix == "crawler" || suffix == "dogbark" || suffix == "headspin" ||
                suffix == "spinninglegs" || suffix == "detachedlimbs")
            {
                return rawName.Substring(0, dash).Trim();
            }
        }
        return rawName.Trim();
    }
#endif
}
