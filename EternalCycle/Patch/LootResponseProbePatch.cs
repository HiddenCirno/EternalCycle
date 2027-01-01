using HarmonyLib;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Match;
using SPTarkov.Server.Core.Services.InRaid;
using System;
using System.Collections.Generic;
using System.Reflection;

namespace EternalCycleServer
{
    /// <summary>
    /// 战利品探针（临时诊断用，可整文件删除）
    ///
    /// 目的：回答"服务端到底有没有把自定义物品放进下发给客户端的战利品里"。
    /// 挂在 LocationLifecycleService.StartLocalRaid 的返回上，直接数 __result.LocationLoot.Loot。
    /// 判据：物品 tpl 是否出现在 Utils.hashIdList 的值集合里 —— 只有走过 ConvertHashID 的
    ///      自定义物品才会进去，原版物品的 24 位 hex id 不会。
    /// </summary>
    public class LootResponseProbePatch : AbstractPatch
    {
        // 直接存 MongoId 结构做比较，避免为每件战利品调用 Template.ToString() 分配字符串。
        private static readonly HashSet<MongoId> _customIds = new HashSet<MongoId>();

        protected override MethodBase GetTargetMethod()
        {
            // 5.0 把 StartLocalRaid 改成了异步的 StartLocalRaidAsync（返回 Task<StartLocalRaidResponseData>）。
            // 旧名字 GetMethod 返回 null → Enable() 抛 PatchException("TargetMethod is null")，
            // 而且它在 try 块里排在最后 —— 一抛就连带把后面那行「已启用」日志也吞掉，看起来像前面的补丁挂了。
            return typeof(LocationLifecycleService).GetMethod("StartLocalRaidAsync", BindingFlags.Public | BindingFlags.Instance);
        }

        [PatchPostfix]
        public static void Postfix(ref Task<StartLocalRaidResponseData> __result)
        {
            // 方法是 async，postfix 拿到的是还没完成的 Task —— 换成包装 Task 去 await，不要 .Result 阻塞
            if (__result != null)
            {
                __result = ProbeAsync(__result);
            }
        }

        private static async Task<StartLocalRaidResponseData> ProbeAsync(Task<StartLocalRaidResponseData> task)
        {
            var result = await task.ConfigureAwait(false);
            Report(result);
            return result;
        }

        private static void Report(StartLocalRaidResponseData __result)
        {
            try
            {
                if (_customIds.Count == 0)
                {
                    foreach (var v in Utils.hashIdList.Values)
                    {
                        if (!string.IsNullOrEmpty(v)) _customIds.Add(new MongoId(v));
                    }
                }

                var loot = __result?.LocationLoot?.Loot;
                if (loot == null)
                {
                    Utils.commonLogger.Warn("[战利品探针] StartLocalRaid 的 LocationLoot.Loot 为空");
                    return;
                }

                int spawnPoints = 0, total = 0, custom = 0;
                var samples = new List<string>();
                foreach (var sp in loot)
                {
                    spawnPoints++;
                    if (sp?.Items == null) continue;
                    foreach (var it in sp.Items)
                    {
                        if (it == null) continue;
                        total++;
                        if (_customIds.Contains(it.Template))
                        {
                            custom++;
                            if (samples.Count < 6)
                            {
                                var tpl = it.Template.ToString();
                                if (!samples.Contains(tpl)) samples.Add(tpl);
                            }
                        }
                    }
                }
                Utils.commonLogger.Info($"[战利品探针] StartLocalRaid 下发 {spawnPoints} 个刷点 / {total} 件物品，其中【自定义物品 {custom} 件】 样例[{string.Join(",", samples)}]");
            }
            catch (Exception ex)
            {
                Utils.commonLogger.Warn($"[战利品探针] 统计失败: {ex.GetType().Name} {ex.Message}");
            }
        }
    }
}
