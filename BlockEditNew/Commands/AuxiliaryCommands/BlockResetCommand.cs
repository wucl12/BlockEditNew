/*
 * 文件：BlockEditNew/Commands/AuxiliaryCommands/BlockResetCommand.cs
 * 职责：把因非均匀/非相似缩放而“变形”的图块实例重置为均匀缩放（或刚体），并可选择同时重置其放置平面。
 * 全局位置：独立辅助命令 BlockReset，由命令行或菜单按钮触发；不进入 ProcessStack，属于对既有实例的批量修复工具。
 * 关键概念：Rhino 无法直接改写实例矩阵，因此采用“先 Delete 原实例、再按同一定义 AddInstanceObject”的方式套用新变换；
 *           InstanceDefinition 索引与 Attributes 被原样保留，只有 Xform 与实例 Id 改变。
 * 注意事项：删除再重建意味着实例 Id 会变化，依赖实例 Id 的外部引用需要重新获取；
 *           命令体带有 TODO: complete command 标记（设置面板已实现，但整体逻辑仍被视为未完成）；
 *           设置项通过 CommandSetting 记忆上次值，命令结束后必须 Dispose 释放 previewer 与 GetOption。
 */
using System;
using System.Collections.Generic;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;

namespace BlockEditNew.Commands.AuxiliaryCommands
{

    /// <summary>
    /// Rhino 命令 "BlockReset"：检查当前选中的 InstanceReference 是否为非均匀/非相似缩放，
    /// 是则重建为均匀缩放或刚体的实例，并可选地把实例的放置平面恢复为世界 XY 方向。是“变形块修复”工具。
    /// </summary>
    public class BlockResetCommand : Command
    {
        /// <summary>
        /// 把当前命令对象保存到静态 Instance，供插件其它代码访问；Rhino 每次实例化命令时都会覆盖它。
        /// </summary>
        public BlockResetCommand()
        {
            Instance = this;
        }

        public override Guid Id => new Guid("8b35994f-4875-46f9-963c-a0627d78bab5");
        /// <summary>
        /// 命令单例。由构造函数写入，供插件内部其它位置引用该命令对象（例如追踪与设置）。
        /// </summary>
        public static BlockResetCommand Instance { get; private set; }

        /// <summary>
        /// 命令英文名 "BlockReset"，外部契约，不可更改。
        /// </summary>
        public override string EnglishName => "BlockReset";

        /// <summary>
        /// 命令入口：先用 CommandSetting 收集“非均匀块是否按刚体重置”“是否重置放置平面”两个开关，
        /// 再扫描文档中“变形”的选中图块实例，逐个体计算校正变换，最后批量删除旧实例并按同一定义重建。
        /// </summary>
        /// <returns>有实例被重置返回 Success；面板被取消返回 Cancel；没有符合条件的实例时打印提示并返回 Nothing。</returns>
        /// <remarks>副作用：删除并重新添加实例对象，实例 Id 改变、选择集重建为本轮新实例。</remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.BlockResetCommand);
            CommandSetting setting = new CommandSetting(doc, Localize.ResetBlockSetting, this);
            string resetScaleString = Localize.ResetScale;
            string resetBlockPlaneString = Localize.ResetBlockPlane;

            setting.AddBool(resetScaleString, false, Localize.RecoverUniform, Localize.RecoverRigid);
            setting.AddBool(resetBlockPlaneString, false, Localize.KeepPlane, Localize.ResetPlane);
            if (setting.LoopSetting() == GetResult.Cancel) return Result.Cancel;
            bool ifRigid = setting.GetBool(resetScaleString);
            bool resetPlane = setting.GetBool(resetBlockPlaneString);
            setting.Dispose();

            // TODO: complete command.
            List<Guid> ids = new List<Guid>();
            List<int> parentIndices = new List<int>();
            List<Transform> transforms = new List<Transform>();
            List<ObjectAttributes> attributes = new List<ObjectAttributes>();

            foreach (RhinoObject obj in doc.Objects)
            {
                if (obj.ObjectType == ObjectType.InstanceReference && obj.IsSelected(false) == 2)
                {
                    InstanceReferenceGeometry instance = obj.Geometry as InstanceReferenceGeometry;
                    bool reset;
                    if (ifRigid) reset = instance.Xform.RigidType == TransformRigidType.NotRigid;
                    else reset = instance.Xform.SimilarityType == TransformSimilarityType.NotSimilarity;
                    if (reset)
                    {
                        Transform transform;
                        if (resetPlane)
                        {
                            Point3d pt = Point3d.Origin;
                            pt.Transform(instance.Xform);
                            transform = Transform.Translation(new Vector3d(pt));
                        }
                        else
                        {
                            Plane plane = Plane.WorldXY;
                            plane.Transform(instance.Xform);
                            transform = Transform.PlaneToPlane(Plane.WorldXY, plane);
                        }

                        ids.Add(obj.Id);
                        transforms.Add(transform);
                        parentIndices.Add(doc.InstanceDefinitions.FindId(instance.ParentIdefId).Index);
                        attributes.Add(obj.Attributes);
                    }
                }
            }

            if (ids.Count > 0)
            {
                doc.Objects.Delete(ids, true);
                ids.Clear();
                for (int i = 0; i < parentIndices.Count; i++)
                {
                    ids.Add(doc.Objects.AddInstanceObject(parentIndices[i], transforms[i], attributes[i]));
                }
                doc.Objects.Select(ids);
                RhinoApp.WriteLine(string.Format(Localize.TransformedBlocks, ids.Count));
                return Result.Success;
            }
            else
            {
                if (ifRigid) RhinoApp.WriteLine(Localize.NoNoneRigidBlockSelected);
                else RhinoApp.WriteLine(Localize.NoNoneUniformedBlockSelected);
                return Result.Nothing;
            }

        }

    }

}
