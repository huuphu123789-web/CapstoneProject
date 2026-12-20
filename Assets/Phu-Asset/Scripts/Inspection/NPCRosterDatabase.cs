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
            if (lowerName.Contains("inspectionzone") || lowerName.Contains("guardsolider") || lowerName.Contains("guardsoldier")) continue;

            bool isMutant = DetermineIsMutantPrefab(prefab, path);
            string displayName = CleanDisplayName(prefab.name);
            Texture2D cccdTex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Phu-Asset/Textures/PaperCheck/CCCD/{prefab.name}.png");
            Texture2D surrenderTex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Phu-Asset/Textures/PaperCheck/SurrenderConfirm/{prefab.name}.png");

            NPCInspectionProfile profile = new NPCInspectionProfile
            {
                npcName = displayName,
                isMutant = isMutant,
                npcPrefab = prefab,
                cccdTexture = cccdTex,
                surrenderConfirmTexture = surrenderTex
            };

            // Nhóm PaperCheck làm giả giấy tờ: giữ 3 chỉ số sinh trắc học BÌNH THƯỜNG để người chơi phải soi giấy tờ mới phát hiện được!
            if (isMutant && path.IndexOf("PaperCheck", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                profile.autoGenerateBiometrics = false;
                profile.bodyTemperature = Mathf.Round(UnityEngine.Random.Range(36.4f, 37.1f) * 10f) / 10f;
                profile.radiationLevel = Mathf.Round(UnityEngine.Random.Range(0.08f, 0.30f) * 100f) / 100f;
                profile.heartRateBpm = Mathf.Round(UnityEngine.Random.Range(68f, 88f));
            }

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

        AssignUniqueDialoguesAndVoicesInternal();

        UnityEditor.EditorUtility.SetDirty(this);
        UnityEditor.AssetDatabase.SaveAssets();
        Debug.Log($"[NPCRosterDatabase] Đã tự động quét thêm {addedNormal} Normal và {addedMutant} Mutant từ Assets/Phu-Asset/Prefabs/NPC và gán đủ lời thoại + voice riêng!");
    }

    [ContextMenu("Tự Động Gán Lời Thoại & Voice Riêng Cho Tất Cả NPC")]
    public void AssignUniqueDialoguesAndVoices()
    {
        int updated = AssignUniqueDialoguesAndVoicesInternal();
        UnityEditor.EditorUtility.SetDirty(this);
        UnityEditor.AssetDatabase.SaveAssets();
        Debug.Log($"[NPCRosterDatabase] Đã gán lời thoại & giọng nói riêng biệt cho {updated} NPC trong Roster Database!");
    }

    private int AssignUniqueDialoguesAndVoicesInternal()
    {
        NPCDialogueLibrary.DialoguePack[] packs = NPCDialogueLibrary.GetAllPacks();
        HashSet<int> usedIndices = new HashSet<int>();
        List<NPCInspectionProfile> all = new List<NPCInspectionProfile>();
        if (normalPool != null) all.AddRange(normalPool);
        if (mutantPool != null) all.AddRange(mutantPool);

        int count = 0;
        for (int i = 0; i < all.Count; i++)
        {
            NPCInspectionProfile npc = all[i];
            if (npc == null) continue;

            // Tự động gán bộ ảnh CCCD & Surrender Confirm riêng của từng NPC (PaperCheck thật/giả + toàn bộ NPC còn lại giấy thật)
            string fileKey = (npc.npcPrefab != null && !string.IsNullOrEmpty(npc.npcPrefab.name)) ? npc.npcPrefab.name : npc.npcName;
            if (!string.IsNullOrEmpty(fileKey))
            {
                Texture2D cccd = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Phu-Asset/Textures/PaperCheck/CCCD/{fileKey}.png");
                Texture2D surr = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Phu-Asset/Textures/PaperCheck/SurrenderConfirm/{fileKey}.png");
                if (cccd != null) npc.cccdTexture = cccd;
                if (surr != null) npc.surrenderConfirmTexture = surr;
            }

            string fullName = NPCDialogueLibrary.NormalizeForMatch(
                (npc.npcName ?? "") + " " + (npc.npcPrefab != null ? npc.npcPrefab.name : "")
            );

            int chosenIdx = -1;
            for (int p = 0; p < packs.Length; p++)
            {
                if (!usedIndices.Contains(p) && NPCDialogueLibrary.MatchesPack(fullName, packs[p]))
                {
                    chosenIdx = p;
                    break;
                }
            }
            if (chosenIdx < 0)
            {
                for (int p = 0; p < packs.Length; p++)
                {
                    if (!usedIndices.Contains(p))
                    {
                        chosenIdx = p;
                        break;
                    }
                }
            }
            if (chosenIdx < 0) continue;

            usedIndices.Add(chosenIdx);
            NPCDialogueLibrary.DialoguePack pack = packs[chosenIdx];

            npc.dialogueOnArrive = pack.arrive;
            npc.defenseDialogues = (string[])pack.defense.Clone();
            npc.dialogueOnApproved = pack.approved;
            npc.dialogueOnDenied = pack.denied;

            if (!string.IsNullOrEmpty(pack.voiceFolder))
            {
                string voiceBase = $"Assets/Phu-Asset/Audio/NPCVoice/{pack.voiceFolder}";
                npc.voiceArriveClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>($"{voiceBase}/Arrive.wav");
                npc.voiceApproveClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>($"{voiceBase}/Approve.wav");
                npc.voiceDenyClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>($"{voiceBase}/Deny.wav");
                npc.defenseVoiceClips = new AudioClip[4];
                for (int d = 0; d < 4; d++)
                {
                    npc.defenseVoiceClips[d] = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>($"{voiceBase}/Defense_{d + 1}.wav");
                }
            }
            else
            {
                npc.voiceArriveClip = null;
                npc.voiceApproveClip = null;
                npc.voiceDenyClip = null;
                npc.defenseVoiceClips = new AudioClip[0];
            }

            count++;
        }

        return count;
    }

    private static bool DetermineIsMutantPrefab(GameObject prefab, string assetPath)
    {
        string lowerName = prefab.name.ToLowerInvariant();
        if (lowerName.Contains("-normal") || lowerName.EndsWith(" normal"))
            return false;

        // Nhóm PaperCheck: 9 NPC có giấy tờ giả (3 cấp độ) cần bị Execute
        if (assetPath.IndexOf("PaperCheck", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            if (lowerName.Contains("henri delacroix") ||
                lowerName.Contains("tran hoang nam") ||
                lowerName.Contains("nguyen thu ha") ||
                lowerName.Contains("lucian lefevre") ||
                lowerName.Contains("pham quoc bao") ||
                lowerName.Contains("isabelle fontaine") ||
                lowerName.Contains("sebastien girard") ||
                lowerName.Contains("oliver bennett") ||
                lowerName.Contains("le duc minh"))
            {
                return true;
            }
            return false;
        }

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
