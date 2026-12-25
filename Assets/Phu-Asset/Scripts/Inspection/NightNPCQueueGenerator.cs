using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Bộ sinh danh sách NPC ngẫu nhiên theo tỉ lệ cho từng Night (mặc định 12 NPC = 6 Normal + 6 Mutant,
/// trong đó gồm 2 NPC cố định chắc chắn xuất hiện để hù dọa người chơi).
/// - Đảm bảo KHÔNG BAO GIỜ trùng NPC trong cùng 1 Night.
/// - Tự động ghi nhớ các NPC đã kiểm tra qua các Night để NPC nào đã kiểm tra rồi sẽ KHÔNG xuất hiện lại nữa!
/// - Hỗ trợ Smart Shuffle: lượt 1 luôn là Normal, 2 NPC cố định tách nửa đầu / nửa cuối đêm, không quá 3 Mutant liên tiếp.
/// </summary>
public static class NightNPCQueueGenerator
{
    private const string PREF_INSPECTED_HISTORY = "BorderAnomaly_InspectedNPCHistory";

    public class Config
    {
        public NPCRosterDatabase database;
        public List<NPCInspectionProfile> fallbackNormalPool;
        public List<NPCInspectionProfile> fallbackMutantPool;
        public List<NPCInspectionProfile> guaranteedScareNPCs;

        public int normalCount = 6;
        public int mutantCount = 6;
        public int minPaperCheckMutantsPerNight = 2;
        public int minPaperCheckNormalsPerNight = 1;
        public bool firstNPCAlwaysNormal = true;
        public bool spreadGuaranteedScares = true;
        public int maxConsecutiveMutants = 3;
        public bool excludeAlreadyInspected = true;
    }

    private static readonly HashSet<string> PaperCheckNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "nguyen minh khoa", "claire beaumont", "do thanh tung", "tran mai linh",
        "henri delacroix", "tran hoang nam", "nguyen thu ha",
        "lucian lefevre", "pham quoc bao", "isabelle fontaine",
        "sebastien girard", "oliver bennett", "le duc minh"
    };

    private static List<NPCInspectionProfile> FilterPaperCheckProfiles(List<NPCInspectionProfile> source)
    {
        List<NPCInspectionProfile> filtered = new List<NPCInspectionProfile>();
        if (source == null) return filtered;
        for (int i = 0; i < source.Count; i++)
        {
            NPCInspectionProfile p = source[i];
            if (p == null) continue;
            string key = GetProfileKey(p);
            string display = (p.npcName ?? "").Trim();
            if (PaperCheckNames.Contains(key) || PaperCheckNames.Contains(display))
            {
                filtered.Add(p);
            }
        }
        return filtered;
    }

    // ================= QUẢN LÝ LỊCH SỬ NPC ĐÃ KIỂM TRA =================

    public static string GetProfileKey(NPCInspectionProfile p)
    {
        if (p == null) return "";
        if (p.npcPrefab != null)
        {
            return p.npcPrefab.name.Trim().ToLowerInvariant();
        }
        return !string.IsNullOrEmpty(p.npcName) ? p.npcName.Trim().ToLowerInvariant() : "";
    }

    public static HashSet<string> GetInspectedKeys()
    {
        HashSet<string> keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string raw = PlayerPrefs.GetString(PREF_INSPECTED_HISTORY, "");
        if (!string.IsNullOrEmpty(raw))
        {
            string[] parts = raw.Split('|');
            for (int i = 0; i < parts.Length; i++)
            {
                string k = parts[i].Trim();
                if (!string.IsNullOrEmpty(k)) keys.Add(k);
            }
        }
        return keys;
    }

    public static void MarkNPCInspected(NPCInspectionProfile profile)
    {
        string key = GetProfileKey(profile);
        if (string.IsNullOrEmpty(key)) return;

        HashSet<string> keys = GetInspectedKeys();
        if (keys.Add(key))
        {
            PlayerPrefs.SetString(PREF_INSPECTED_HISTORY, string.Join("|", keys));
            PlayerPrefs.Save();
        }
    }

    public static void ResetInspectedHistory()
    {
        PlayerPrefs.DeleteKey(PREF_INSPECTED_HISTORY);
        PlayerPrefs.Save();
        Debug.Log("[NightNPCQueueGenerator] Đã xóa lịch sử NPC đã kiểm tra (New Game / Reset).");
    }

    // ================= SINH DANH SÁCH NPC CHO NIGHT =================

    public static List<NPCInspectionProfile> Generate(Config cfg)
    {
        List<NPCInspectionProfile> result = new List<NPCInspectionProfile>();
        if (cfg == null) return result;

        int targetNormals = Mathf.Max(0, cfg.normalCount);
        int targetMutants = Mathf.Max(0, cfg.mutantCount);
        int totalTarget = targetNormals + targetMutants;
        if (totalTarget <= 0) return result;

        HashSet<string> inspectedHistory = cfg.excludeAlreadyInspected
            ? GetInspectedKeys()
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Bộ khóa đã dùng TRONG CHÍNH NIGHT NÀY (đảm bảo tuyệt đối không trùng 2 lần trong 1 Night)
        HashSet<string> usedInThisNight = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // 1. Tập hợp kho nguồn & khử trùng lặp ngay từ đầu
        List<NPCInspectionProfile> srcNormals = CollectUniqueProfiles(
            cfg.database != null ? cfg.database.normalPool : null,
            cfg.fallbackNormalPool,
            expectedMutant: false
        );

        List<NPCInspectionProfile> srcMutants = CollectUniqueProfiles(
            cfg.database != null ? cfg.database.mutantPool : null,
            cfg.fallbackMutantPool,
            expectedMutant: true
        );

        // 2. Lấy danh sách NPC cố định hù dọa (không trùng nhau)
        List<NPCInspectionProfile> guaranteed = new List<NPCInspectionProfile>();
        int guaranteedMutants = 0;
        int guaranteedNormals = 0;

        if (cfg.guaranteedScareNPCs != null)
        {
            for (int i = 0; i < cfg.guaranteedScareNPCs.Count; i++)
            {
                NPCInspectionProfile g = cfg.guaranteedScareNPCs[i];
                if (g == null || g.npcPrefab == null) continue;
                if (guaranteed.Count >= totalTarget) break;

                string key = GetProfileKey(g);
                if (!string.IsNullOrEmpty(key) && usedInThisNight.Contains(key)) continue;

                NPCInspectionProfile clone = NPCRosterDatabase.CloneProfile(g);
                guaranteed.Add(clone);
                if (!string.IsNullOrEmpty(key)) usedInThisNight.Add(key);

                if (clone.isMutant) guaranteedMutants++;
                else guaranteedNormals++;
            }
        }

        // 3. Rút ngẫu nhiên phần Đột biến còn lại (đảm bảo mỗi Night có ít nhất 2 NPC giả giấy tờ PaperCheck ngẫu nhiên!)
        int neededMutants = Mathf.Max(0, targetMutants - guaranteedMutants);
        List<NPCInspectionProfile> pickedMutants = new List<NPCInspectionProfile>();
        int wantPaperMutants = Mathf.Min(neededMutants, Mathf.Max(0, cfg.minPaperCheckMutantsPerNight));
        if (wantPaperMutants > 0)
        {
            List<NPCInspectionProfile> paperMutantSrc = FilterPaperCheckProfiles(srcMutants);
            pickedMutants.AddRange(PickUniqueProfiles(paperMutantSrc, wantPaperMutants, isMutantFlag: true, usedInThisNight, inspectedHistory));
        }
        int remMutants = Mathf.Max(0, neededMutants - pickedMutants.Count);
        if (remMutants > 0)
        {
            pickedMutants.AddRange(PickUniqueProfiles(srcMutants, remMutants, isMutantFlag: true, usedInThisNight, inspectedHistory));
        }

        // 4. Rút ngẫu nhiên phần Người thường còn lại (đảm bảo mỗi Night có ít nhất 1 NPC giấy thật nhóm PaperCheck!)
        int neededNormals = Mathf.Max(0, targetNormals - guaranteedNormals);
        List<NPCInspectionProfile> pickedNormals = new List<NPCInspectionProfile>();
        int wantPaperNormals = Mathf.Min(neededNormals, Mathf.Max(0, cfg.minPaperCheckNormalsPerNight));
        if (wantPaperNormals > 0)
        {
            List<NPCInspectionProfile> paperNormalSrc = FilterPaperCheckProfiles(srcNormals);
            pickedNormals.AddRange(PickUniqueProfiles(paperNormalSrc, wantPaperNormals, isMutantFlag: false, usedInThisNight, inspectedHistory));
        }
        int remNormals = Mathf.Max(0, neededNormals - pickedNormals.Count);
        if (remNormals > 0)
        {
            pickedNormals.AddRange(PickUniqueProfiles(srcNormals, remNormals, isMutantFlag: false, usedInThisNight, inspectedHistory));
        }

        // 5. Xáo trộn thông minh (Smart Shuffle) đảm bảo nhịp kinh dị
        result = BuildPacedQueue(
            pickedNormals,
            pickedMutants,
            guaranteed,
            cfg.firstNPCAlwaysNormal,
            cfg.spreadGuaranteedScares,
            Mathf.Max(1, cfg.maxConsecutiveMutants)
        );

        LogGeneratedSummary(result, guaranteed, inspectedHistory.Count);
        return result;
    }

    private static List<NPCInspectionProfile> CollectUniqueProfiles(
        List<NPCInspectionProfile> primary,
        List<NPCInspectionProfile> fallback,
        bool expectedMutant)
    {
        List<NPCInspectionProfile> list = new List<NPCInspectionProfile>();
        List<NPCInspectionProfile> source = (primary != null && primary.Count > 0) ? primary : fallback;
        if (source == null) return list;

        HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < source.Count; i++)
        {
            NPCInspectionProfile p = source[i];
            if (p == null || p.npcPrefab == null) continue;
            string key = GetProfileKey(p);
            if (!string.IsNullOrEmpty(key) && !seen.Add(key)) continue;
            list.Add(p);
        }

        if (list.Count == 0)
        {
            Debug.LogWarning($"[NightNPCQueueGenerator] Kho {(expectedMutant ? "Mutant" : "Normal")} đang trống! Hãy gán NPCRosterDatabase hoặc bấm Quét lại NPC.");
        }
        return list;
    }

    /// <summary>
    /// Rút ngẫu nhiên tối đa `count` NPC DUY NHẤT:
    /// - Ưu tiên 1: Các NPC chưa từng kiểm tra ở Night trước và chưa có trong Night này.
    /// - Ưu tiên 2 (chỉ khi kho chưa kiểm tra đã cạn sạch): Các NPC khác chưa có trong Night này.
    /// - TUYỆT ĐỐI không bao giờ lấy trùng 1 NPC 2 lần trong cùng 1 Night!
    /// </summary>
    private static List<NPCInspectionProfile> PickUniqueProfiles(
        List<NPCInspectionProfile> pool,
        int count,
        bool isMutantFlag,
        HashSet<string> usedInThisNight,
        HashSet<string> inspectedHistory)
    {
        List<NPCInspectionProfile> picked = new List<NPCInspectionProfile>();
        if (count <= 0 || pool == null || pool.Count == 0) return picked;

        List<NPCInspectionProfile> freshPool = new List<NPCInspectionProfile>();
        List<NPCInspectionProfile> previouslyInspectedPool = new List<NPCInspectionProfile>();

        for (int i = 0; i < pool.Count; i++)
        {
            NPCInspectionProfile p = pool[i];
            string key = GetProfileKey(p);
            if (string.IsNullOrEmpty(key) || usedInThisNight.Contains(key)) continue;

            if (inspectedHistory.Contains(key))
                previouslyInspectedPool.Add(p);
            else
                freshPool.Add(p);
        }

        ShuffleList(freshPool);
        ShuffleList(previouslyInspectedPool);

        // Lấy từ kho chưa từng kiểm tra trước
        for (int i = 0; i < freshPool.Count && picked.Count < count; i++)
        {
            NPCInspectionProfile clone = NPCRosterDatabase.CloneProfile(freshPool[i]);
            clone.isMutant = isMutantFlag;
            picked.Add(clone);
            usedInThisNight.Add(GetProfileKey(clone));
        }

        // Nếu đã kiểm tra gần hết toàn bộ kho qua nhiều Night -> bổ sung từ phần còn lại (vẫn không trùng trong cùng Night)
        if (picked.Count < count && previouslyInspectedPool.Count > 0)
        {
            Debug.Log($"[NightNPCQueueGenerator] Kho {(isMutantFlag ? "Mutant" : "Normal")} mới chỉ còn {freshPool.Count}/{count} NPC chưa kiểm tra -> lấy thêm từ kho cũ (vẫn không trùng trong Night này).");
            for (int i = 0; i < previouslyInspectedPool.Count && picked.Count < count; i++)
            {
                NPCInspectionProfile clone = NPCRosterDatabase.CloneProfile(previouslyInspectedPool[i]);
                clone.isMutant = isMutantFlag;
                picked.Add(clone);
                usedInThisNight.Add(GetProfileKey(clone));
            }
        }

        if (picked.Count < count)
        {
            Debug.LogWarning($"[NightNPCQueueGenerator] Kho {(isMutantFlag ? "Mutant" : "Normal")} chỉ có {picked.Count} NPC duy nhất (cần {count}). Hãy bấm chuột phải NPCRosterDatabase -> 'Tự Động Quét NPC' để cập nhật các prefab mới thêm!");
        }

        return picked;
    }

    private static List<NPCInspectionProfile> BuildPacedQueue(
        List<NPCInspectionProfile> randomNormals,
        List<NPCInspectionProfile> randomMutants,
        List<NPCInspectionProfile> guaranteed,
        bool firstNPCAlwaysNormal,
        bool spreadGuaranteedScares,
        int maxConsecutiveMutants)
    {
        int total = randomNormals.Count + randomMutants.Count + guaranteed.Count;
        if (total == 0) return new List<NPCInspectionProfile>();

        List<NPCInspectionProfile> bestCandidate = null;
        int bestMaxStreak = int.MaxValue;

        const int maxAttempts = 60;
        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            NPCInspectionProfile[] slots = new NPCInspectionProfile[total];
            List<NPCInspectionProfile> normalsPool = new List<NPCInspectionProfile>(randomNormals);
            List<NPCInspectionProfile> mutantsPool = new List<NPCInspectionProfile>(randomMutants);
            ShuffleList(normalsPool);
            ShuffleList(mutantsPool);

            // 1. Giữ lượt đầu tiên (index 0) luôn là Normal nếu có
            int startSlotForGuaranteed = 0;
            if (firstNPCAlwaysNormal && normalsPool.Count > 0)
            {
                slots[0] = normalsPool[0];
                normalsPool.RemoveAt(0);
                startSlotForGuaranteed = 1;
            }

            // 2. Xếp các NPC cố định hù dọa tách đều nửa đầu & nửa cuối đêm (không đứng sát nhau)
            List<NPCInspectionProfile> shuffledGuaranteed = new List<NPCInspectionProfile>(guaranteed);
            ShuffleList(shuffledGuaranteed);

            if (spreadGuaranteedScares && shuffledGuaranteed.Count > 0)
            {
                PlaceGuaranteedSpread(slots, shuffledGuaranteed, startSlotForGuaranteed);
            }
            else
            {
                List<int> free = GetEmptyIndices(slots);
                ShuffleList(free);
                for (int i = 0; i < shuffledGuaranteed.Count && i < free.Count; i++)
                {
                    slots[free[i]] = shuffledGuaranteed[i];
                }
            }

            // 3. Đổ toàn bộ Normal & Mutant ngẫu nhiên còn lại vào các slot trống
            List<NPCInspectionProfile> remaining = new List<NPCInspectionProfile>();
            remaining.AddRange(normalsPool);
            remaining.AddRange(mutantsPool);
            ShuffleList(remaining);

            List<int> emptySlots = GetEmptyIndices(slots);
            for (int i = 0; i < emptySlots.Count && i < remaining.Count; i++)
            {
                slots[emptySlots[i]] = remaining[i];
            }

            List<NPCInspectionProfile> candidate = new List<NPCInspectionProfile>(total);
            for (int i = 0; i < total; i++)
            {
                if (slots[i] != null) candidate.Add(slots[i]);
            }

            int streak = ComputeMaxMutantStreak(candidate);
            if (streak < bestMaxStreak)
            {
                bestMaxStreak = streak;
                bestCandidate = candidate;
            }

            if (streak <= maxConsecutiveMutants)
            {
                return candidate;
            }
        }

        return bestCandidate ?? new List<NPCInspectionProfile>();
    }

    private static void PlaceGuaranteedSpread(
        NPCInspectionProfile[] slots,
        List<NPCInspectionProfile> guaranteed,
        int minStartIndex)
    {
        int total = slots.Length;
        int gCount = guaranteed.Count;

        if (gCount == 2 && total >= 8)
        {
            int firstMin = Mathf.Clamp(2, minStartIndex, total - 1);
            int firstMax = Mathf.Clamp(total / 2 - 1, firstMin, total - 2);
            int idx1 = UnityEngine.Random.Range(firstMin, firstMax + 1);
            slots[idx1] = guaranteed[0];

            int secondMin = Mathf.Max(idx1 + 2, total / 2 + 1);
            secondMin = Mathf.Clamp(secondMin, minStartIndex, total - 1);
            int idx2 = UnityEngine.Random.Range(secondMin, total);
            if (slots[idx2] != null)
            {
                List<int> free = GetEmptyIndices(slots);
                if (free.Count > 0) idx2 = free[free.Count - 1];
            }
            slots[idx2] = guaranteed[1];
            return;
        }

        int usableStart = Mathf.Min(minStartIndex, total - 1);
        int usableSpan = Mathf.Max(1, total - usableStart);
        float segmentSize = (float)usableSpan / gCount;

        for (int i = 0; i < gCount; i++)
        {
            int segStart = usableStart + Mathf.FloorToInt(i * segmentSize);
            int segEnd = usableStart + Mathf.FloorToInt((i + 1) * segmentSize) - 1;
            segStart = Mathf.Clamp(segStart, usableStart, total - 1);
            segEnd = Mathf.Clamp(segEnd, segStart, total - 1);

            List<int> segFree = new List<int>();
            for (int idx = segStart; idx <= segEnd; idx++)
            {
                if (slots[idx] == null) segFree.Add(idx);
            }

            if (segFree.Count > 0)
            {
                int pick = segFree[UnityEngine.Random.Range(0, segFree.Count)];
                slots[pick] = guaranteed[i];
            }
            else
            {
                List<int> anyFree = GetEmptyIndices(slots);
                if (anyFree.Count > 0)
                {
                    slots[anyFree[UnityEngine.Random.Range(0, anyFree.Count)]] = guaranteed[i];
                }
            }
        }
    }

    private static List<int> GetEmptyIndices(NPCInspectionProfile[] slots)
    {
        List<int> free = new List<int>();
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] == null) free.Add(i);
        }
        return free;
    }

    private static int ComputeMaxMutantStreak(List<NPCInspectionProfile> queue)
    {
        int maxStreak = 0;
        int current = 0;
        for (int i = 0; i < queue.Count; i++)
        {
            if (queue[i] != null && queue[i].isMutant)
            {
                current++;
                if (current > maxStreak) maxStreak = current;
            }
            else
            {
                current = 0;
            }
        }
        return maxStreak;
    }

    private static void ShuffleList<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            T tmp = list[i];
            list[i] = list[j];
            list[j] = tmp;
        }
    }

    private static void LogGeneratedSummary(List<NPCInspectionProfile> queue, List<NPCInspectionProfile> guaranteed, int skippedCount)
    {
        int normals = 0;
        int mutants = 0;
        StringBuilder sb = new StringBuilder();

        for (int i = 0; i < queue.Count; i++)
        {
            NPCInspectionProfile p = queue[i];
            if (p == null) continue;
            if (p.isMutant) mutants++;
            else normals++;

            bool isFixed = false;
            for (int j = 0; j < guaranteed.Count; j++)
            {
                if (ReferenceEquals(p, guaranteed[j]))
                {
                    isFixed = true;
                    break;
                }
            }

            string tag = p.isMutant
                ? (isFixed ? "[MUTANT ★ CỐ ĐỊNH]" : "[MUTANT]")
                : (isFixed ? "[NORMAL ★ CỐ ĐỊNH]" : "[Normal]");
            string prefabLabel = p.npcPrefab != null ? p.npcPrefab.name : "NoPrefab";
            sb.AppendLine($"  #{i + 1:D2} {tag} {p.npcName} ({prefabLabel})");
        }

        Debug.Log($"[NightNPCQueueGenerator] Đã sinh {queue.Count} NPC KHÔNG TRÙNG ({normals} Normal / {mutants} Mutant, {guaranteed.Count} Cố Định, đã loại {skippedCount} NPC từng kiểm tra):\n{sb}");
    }
}
