using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using static EternalCycleServer.ContextManager;

namespace EternalCycleServer
{
    /// <summary>
    /// 对战利品生成进行操作处理的工具类
    /// </summary>
    public static class LootUtils
    {
        /// <summary>
        /// 统一获取地图引用
        /// </summary>
        private static IEnumerable<Location> GetValidLocations(LoadModContext context)
        {
            //直接调用SPT内部的字典方法
            return context.DB.GetLocations()
                .GetDictionary()
                .Values
                .Where(loc => loc != null);
        }

        /// <summary>
        /// 为自定义物品添加静态战利品生成
        /// </summary>
        /// <param name="template">自定义物品对象</param>
        /// <param name="context">上下文实例</param>
        /// <returns>自定义物品对象</returns>
        public static CustomItemTemplate AddStaticLoot(this CustomItemTemplate template, LoadModContext context)
        {
            if (template.CustomProps is not LootableItemProps lootableItemProps || !lootableItemProps.CanFindInRaid) return template;
            if (lootableItemProps.StaticLoot == false) return template;
            MongoId addedid = template.Id.ConvertHashID();
            float relative = (lootableItemProps.UseCustomData == true && lootableItemProps.StaticLoot == true)
             ? lootableItemProps.StaticLootDivisor
             : 2f;
            if (lootableItemProps.CustomStaticLootTarget == null)
            {
                AddStaticLoot(addedid, template.TargetId, context, relative);
            }
            else
            {
                if (lootableItemProps.CustomStaticLootTarget.IsList)
                {
                    foreach(var item in lootableItemProps.CustomStaticLootTarget.List)
                    {
                        AddStaticLoot(addedid, item, context, relative);
                    }
                }
                else
                {
                    AddStaticLoot(addedid, lootableItemProps.CustomStaticLootTarget.Item, context, relative);
                }
            }
            return template;
        }

        public static void AddStaticLoot(MongoId itemid, MongoId targetid, LoadModContext context, float relative)
        {
            foreach (var location in GetValidLocations(context))
            {
                if (location.StaticLoot == null) continue;
                location.StaticLoot.AddTransformer(staticlootDict =>
                {
                    int scanned = 0, matched = 0, added = 0;
                    foreach (var loot in staticlootDict.Values)
                    {
                        scanned++;
                        //防止重复战利品
                        if (loot.ItemDistribution.Any(d => d.Tpl == itemid)) continue;
                        //判断目标
                        var loottarget = loot.ItemDistribution.FirstOrDefault(l => l.Tpl == targetid);
                        if (loottarget != null)
                        {
                            matched++;
                            //用工具类避免GC问题
                            loot.ItemDistribution = Utils.AddToArray(loot.ItemDistribution.ToArray(), new ItemDistribution
                            {
                                Tpl = itemid,
                                RelativeProbability = loottarget.RelativeProbability / relative
                            });
                                added++;
                        }
                    }
                                        LootProbe.Report("静态战利品", LocationNameOf(context, location), scanned, matched, added);
return staticlootDict;
                });
            }
        }

        /// <summary>
        /// 为自定义物品添加动态战利品生成
        /// </summary>
        /// <param name="template">自定义物品对象</param>
        /// <param name="context">上下文实例</param>
        /// <returns>自定义物品对象</returns>
        public static CustomItemTemplate AddLooseLoot(this CustomItemTemplate template, LoadModContext context)
        {
            if (template.CustomProps is not LootableItemProps lootableItemProps || !lootableItemProps.CanFindInRaid) return template;
            if (lootableItemProps.MapLoot == false) return template;

            MongoId addedid = template.Id.ConvertHashID();
            float relative = (lootableItemProps.UseCustomData == true && lootableItemProps.MapLoot == true)
                ? lootableItemProps.MapLootDivisor
                : 4f;
            if(lootableItemProps.CustomMapLootTarget == null)
            {
                AddLooseLoot(addedid, template.TargetId, context, relative);
            }
            else
            {
                if (lootableItemProps.CustomMapLootTarget.IsList)
                {
                    foreach (var item in lootableItemProps.CustomMapLootTarget.List)
                    {
                        AddLooseLoot(addedid, item, context, relative);
                    }
                }
                else
                {
                    AddLooseLoot(addedid, lootableItemProps.CustomMapLootTarget.Item, context, relative);
                }
            }
            return template;
        }

        public static void AddLooseLoot(MongoId itemid, MongoId targetid, LoadModContext context, float relative)
        {
            foreach (var location in GetValidLocations(context))
            {
                //忘了防御....
                if (location.LooseLoot == null) continue;
                location.LooseLoot.AddTransformer(looseloot =>
                {
                    int scanned = 0, matched = 0, added = 0;
                    foreach (var spawnpoint in looseloot.Spawnpoints)
                    {
                        scanned++;
                        if (spawnpoint.Template?.Items == null || spawnpoint.ItemDistribution == null) continue;
                        //重复检查
                        if (spawnpoint.Template.Items.Any(i => i.Template == itemid)) continue;

                        var loottarget = spawnpoint.Template.Items.FirstOrDefault(i => i.Template == targetid);
                        if (loottarget != null)
                        {
                            matched++;
                            var targetkey = $"{itemid}_{loottarget.Id}";
                            var lootid = targetkey.ConvertHashID();

                            var disttarget = spawnpoint.ItemDistribution.FirstOrDefault(i => i.ComposedKey.Key == loottarget.ComposedKey);
                            if (disttarget != null)
                            {
                                //双数组添加物品刷新
                                spawnpoint.Template.Items = Utils.AddToArray(spawnpoint.Template.Items.ToArray(), new SptLootItem
                                {
                                    ComposedKey = targetkey,
                                    Id = lootid,
                                    Template = itemid
                                });
                                spawnpoint.ItemDistribution = Utils.AddToArray(spawnpoint.ItemDistribution.ToArray(), new LooseLootItemDistribution
                                {
                                    ComposedKey = new ComposedKey { Key = targetkey },
                                    RelativeProbability = disttarget.RelativeProbability / relative
                                });
                                added++;
                            }
                        }
                    }
                                        LootProbe.Report("散落战利品", LocationNameOf(context, location), scanned, matched, added);
return looseloot;
                });
            }
        }

        /// <summary>
        /// 为预设处理动态战利品生成
        /// </summary>
        /// <param name="itemPreset">预设内容</param>
        /// <param name="targetid">目标ID</param>
        /// <param name="context">上下文实例</param>
        public static void AddPresetLoot(List<Item> itemPreset, MongoId targetid, LoadModContext context)
        {
            if (itemPreset == null || itemPreset.Count == 0) return;
            foreach (var location in GetValidLocations(context))
            {
                if (location.LooseLoot == null) continue;
                //VulcanLog.Debug($"尝试生成战利品: {lootableItemProps.Name}", logger);
                location.LooseLoot.AddTransformer(looseloot =>
                {
                    foreach (var spawnpoint in looseloot.Spawnpoints)
                    {
                        if (spawnpoint.Template?.Items == null || spawnpoint.ItemDistribution == null) continue;
                        //查找目标
                        var loottarget = spawnpoint.Template.Items.FirstOrDefault(i => i.Template == targetid);
                        if (loottarget != null)
                        {
                            var lootkey = loottarget.ComposedKey;
                            var targetkey = ($"{lootkey}_{loottarget.Id}_{DateTime.Now.Ticks.ToString()}").ConvertHashID();

                            var disttarget = spawnpoint.ItemDistribution.FirstOrDefault(i => i.ComposedKey.Key == lootkey);
                            if (disttarget != null)
                            {
                                //解析武器树
                                List<Item> presetlist = itemPreset.RegenerateItemListData(targetkey, context);
                                if (presetlist == null || presetlist.Count == 0) continue;

                                var itemsArray = spawnpoint.Template.Items.ToArray();
                                //添加物品
                                itemsArray = Utils.AddToArray(itemsArray, new SptLootItem
                                {
                                    Id = presetlist[0].Id,
                                    Template = presetlist[0].Template,
                                    Upd = presetlist[0].Upd,
                                    ComposedKey = targetkey
                                });
                                for (var i = 1; i < presetlist.Count; i++)
                                {
                                    itemsArray = Utils.AddToArray(itemsArray, new SptLootItem
                                    {
                                        Id = presetlist[i].Id,
                                        Template = presetlist[i].Template,
                                        ParentId = presetlist[i].ParentId,
                                        SlotId = presetlist[i].SlotId,
                                        Upd = presetlist[i].Upd
                                    });
                                }
                                //返回物品树
                                spawnpoint.Template.Items = itemsArray;
                                //分摊权重
                                spawnpoint.ItemDistribution = Utils.AddToArray(spawnpoint.ItemDistribution.ToArray(), new LooseLootItemDistribution
                                {
                                    ComposedKey = new ComposedKey { Key = targetkey },
                                    RelativeProbability = disttarget.RelativeProbability / 1f // 保持原版独立几率
                                });
                            }
                        }
                    }
                    return looseloot;
                });
            }
        }
        /// <summary>
        /// 探针用：反查 location 对象在位置字典里的键名（地图名）。
        /// </summary>
        private static string LocationNameOf(LoadModContext context, Location location)
        {
            if (location == null) return "?";
            foreach (var kv in context.DB.GetLocations().GetDictionary())
            {
                if (ReferenceEquals(kv.Value, location)) return kv.Key;
            }
            return "?";
        }
    }

    /// <summary>
    /// 战利品注入探针 —— 临时诊断用，可随时删除。
    /// 目的：确认 SPT 5.0 下 location 战利品的 LazyLoad transformer 是否真的被执行、
    /// 目标匹配是否成功。每个 (类型, 地图) 最多输出两行：第一次执行、第一次命中。
    /// </summary>
    internal static class LootProbe
    {
        private static readonly HashSet<string> FirstRun = new HashSet<string>();
        private static readonly HashSet<string> FirstHit = new HashSet<string>();
        private static readonly object Gate = new object();

        public static void Report(string kind, string location, int scanned, int matched, int added)
        {
            if (location == null) location = "?";
            var key = kind + "/" + location;
            bool logFirst, logHit = false;
            lock (Gate)
            {
                logFirst = FirstRun.Add(key);
                if (matched > 0) logHit = FirstHit.Add(key);
            }
            if (logFirst)
            {
                Utils.commonLogger.Info($"[战利品探针] {kind} {location}: transformer 已执行 — 扫描 {scanned}，命中目标 {matched}，注入 {added}");
            }
            else if (logHit)
            {
                Utils.commonLogger.Info($"[战利品探针] {kind} {location}: 命中成功 — 扫描 {scanned}，命中目标 {matched}，注入 {added}");
            }
        }
    }
}
