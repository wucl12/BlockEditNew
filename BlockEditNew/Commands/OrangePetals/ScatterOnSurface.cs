/*
 * 文件：BlockEditNew/Commands/OrangePetals/ScatterOnSurface.cs
 * 职责：在目标曲面上散布源几何的命令；提供数量、随机种子、旋转与 Z 轴选项的实时预览与烘焙。
 * 全局位置：OrangePetals 独立放置命令，与 Scatter 共用变换工具与图块几何展开；由命令 ScatterOnSurface 触发，不进入 ProcessStack。
 * 关键概念：选项与预览由 PreviewSolidWires 托管；使用 Scatter.GetTransforms(..., Surface, ...) 计算曲面上的变换；支持 Curve、Mesh、Brep、Surface、Extrusion 与图块实例。
 * 注意事项：取消或结束时必须 Clear 并停用预览 conduit；命令入口已调用 Usage.Mark；Option 和预览资源的释放见各分支。
 */
using System;
using System.Collections.Generic;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace BlockEditNew.Commands.OrangePetals
{

    public class ScatterOnSurface : Command
    {
        static ScatterOnSurface _instance;
        public ScatterOnSurface()
        {
            _instance = this;
            this.conduit = new PreviewSolidWires();
        }
        public override Guid Id => new Guid("006ff86f-7345-4212-9ab2-49ab7a61f3cb");
        public static ScatterOnSurface Instance
        {
            get { return _instance; }
        }
        public override string EnglishName
        {
            get { return "ScatterOnSurface"; }
        }
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.ScatterOnSurface);
            Result result = RhinoGet.GetOneObject("Select Target Surface", false, ObjectType.Surface, out ObjRef targetObj);
            if (result == Result.Success)
            {
                doc.Objects.Select(targetObj, false);
                result = RhinoGet.GetOneObject("Select Scattor Geometry", false, ObjectType.AnyObject, out ObjRef geoObj);
                if (result == Result.Success)
                {
                    this.conduit.Clear();
                    conduit.Enabled = true;
                    ObjectAttributes attributes = geoObj.Object().Attributes;
                    GeometryBase ge = geoObj.Geometry();
                    Surface surface = targetObj.Surface();
                    surface.SetDomain(0, new Interval(0, 1));
                    surface.SetDomain(1, new Interval(0, 1));
                    List<Transform> transes = new List<Transform>();
                    doc.Views.Redraw();
                    Random randomSeed = new Random();
                    int scattorCount = base.Settings.GetInteger("scattorCount", 10);
                    int seed = randomSeed.Next(100);
                    bool scattorRotate = base.Settings.GetBool("scattorRotate", true);
                    bool keepZAxis = base.Settings.GetBool("keepZAxis", true);
                    OptionInteger optionCount = new OptionInteger(scattorCount, 1, 100000);
                    OptionInteger optionSeed = new OptionInteger(seed, 0, 100000);
                    OptionToggle optionRotate = new OptionToggle(scattorRotate, "Rigid", "Rotate");
                    OptionToggle optionZAxis = new OptionToggle(keepZAxis, "KeepZAxis", "FlowZAxis");
                    GetOption gp = new GetOption();
                    gp.SetCommandPrompt("ScattorOption:");
                    gp.AcceptNothing(true);
                    if (!PreviewResult(doc, scattorRotate, keepZAxis, scattorCount, ge, surface, seed, ref transes))
                    {
                        this.conduit.Clear();
                        conduit.Enabled = false;
                        return Result.Failure;
                    }
                    for (; ; )
                    {
                        gp.ClearCommandOptions();
                        int indexScattorCount = gp.AddOptionInteger("ScattorCount", ref optionCount);
                        int indexScattorSeed = gp.AddOptionInteger("RandomSeed", ref optionSeed);
                        int indexKeepZAxis = gp.AddOptionToggle("KeepZAxis", ref optionZAxis);
                        int indexScattorRotate = gp.AddOptionToggle("IfRotate", ref optionRotate);
                        GetResult res = gp.Get();
                        if (res == GetResult.Option)
                        {
                            CommandLineOption option = gp.Option();
                            if (option != null)
                            {
                                if (option.Index == indexScattorCount)
                                {
                                    scattorCount = optionCount.CurrentValue;
                                }
                                else if (option.Index == indexScattorRotate)
                                {
                                    scattorRotate = optionRotate.CurrentValue;
                                }
                                else if (option.Index == indexScattorSeed)
                                {
                                    seed = optionSeed.CurrentValue;
                                }
                                else if (option.Index == indexKeepZAxis)
                                {
                                    keepZAxis = optionZAxis.CurrentValue;
                                }
                                doc.Views.Redraw();
                                PreviewResult(doc, scattorRotate, keepZAxis, scattorCount, ge, surface, seed, ref transes);
                            }
                            continue;
                        }
                        if (res != GetResult.Nothing)
                        {
                            this.conduit.Clear();
                            conduit.Enabled = false;
                            return Result.Cancel;
                        }
                        break;
                    }
                    base.Settings.SetInteger("scattorCount", scattorCount);
                    base.Settings.SetBool("scattorRotate", scattorRotate);
                    BakeResult(doc, ge, transes, attributes);
                    optionCount.Dispose();
                    optionRotate.Dispose();
                    optionZAxis.Dispose();
                    optionSeed.Dispose();
                    this.conduit.Clear();
                    conduit.Enabled = false;
                    return Result.Success;
                }
                else return result;
            }
            else return result;
        }
        private readonly PreviewSolidWires conduit;
        private bool PreviewResult(RhinoDoc doc, bool rotate, bool keepZAxis, int count, GeometryBase ge, Surface surface, int seed, ref List<Transform> transes)
        {
            this.conduit.Clear();
            BoundingBox box;
            Brep previewBrep;
            switch (ge.ObjectType)
            {
                case ObjectType.InstanceReference:
                    InstanceReferenceGeometry instance = ge as InstanceReferenceGeometry;
                    InstanceDefinition instanceDefinition = doc.InstanceDefinitions.FindId(instance.ParentIdefId);
                    List<GeometryBase> geosInInstance = new List<GeometryBase>();
                    Scatter.GetGeosFromInstance(doc, instanceDefinition, instance.Xform, ref geosInInstance);
                    box = BoundingBox.Empty;
                    foreach (GeometryBase geo in geosInInstance)
                    {
                        box.Union(geo.GetBoundingBox(true));
                    }
                    previewBrep = box.ToBrep();
                    this.conduit.breps.Add(previewBrep);
                    goto BrepPreview;
                case ObjectType.Brep:
                    previewBrep = ge as Brep;
                    goto BrepPreview;
                case ObjectType.Surface:
                    Surface srf = ge as Surface;
                    previewBrep = srf.ToBrep();
                    goto BrepPreview;
                case ObjectType.Extrusion:
                    Extrusion extrusion = ge as Extrusion;
                    previewBrep = extrusion.ToBrep();
                    goto BrepPreview;
                case ObjectType.Curve:
                    Curve crv = ge as Curve;
                    box = crv.GetBoundingBox(true);
                    transes = Scatter.GetTransforms(rotate, keepZAxis, count, box.PointAt(0.5, 0.5, 0), surface, seed);
                    foreach (Transform trans in transes)
                    {
                        Curve newCurve = crv.DuplicateCurve();
                        newCurve.Transform(trans);
                        this.conduit.curves.Add(newCurve);
                    }
                    doc.Views.Redraw();
                    break;
                case ObjectType.Mesh:
                    Mesh mesh = ge as Mesh;
                    box = mesh.GetBoundingBox(false);
                    transes = Scatter.GetTransforms(rotate, keepZAxis, count, box.PointAt(0.5, 0.5, 0), surface, seed);
                    foreach (Transform trans in transes)
                    {
                        Mesh newMesh = mesh.DuplicateMesh();
                        newMesh.Transform(trans);
                        this.conduit.meshs.Add(newMesh);
                    }
                    doc.Views.Redraw();
                    break;
                default:
                    RhinoApp.WriteLine("Do not support GeoType: " + ge.ObjectType.ToString());
                    return false;
            }
            return true;
        BrepPreview:
            box = previewBrep.GetBoundingBox(true);
            transes = Scatter.GetTransforms(rotate, keepZAxis, count, box.PointAt(0.5, 0.5, 0), surface, seed);
            foreach (Transform trans in transes)
            {
                Brep newBrep = previewBrep.DuplicateBrep();
                newBrep.Transform(trans);
                this.conduit.breps.Add(newBrep);
            }
            doc.Views.Redraw();
            return true;
        }
        private void BakeResult(RhinoDoc doc, GeometryBase ge, List<Transform> transes, ObjectAttributes attributes)
        {
            if (ge.ObjectType == ObjectType.InstanceReference)
            {
                InstanceReferenceGeometry instance = ge as InstanceReferenceGeometry;
                InstanceDefinition instanceDefinition = doc.InstanceDefinitions.FindId(instance.ParentIdefId);
                foreach (Transform transform in transes)
                {
                    Plane plane = Plane.WorldXY;
                    plane.Transform(instance.Xform);
                    plane.Transform(transform);
                    Transform trans = Transform.PlaneToPlane(Plane.WorldXY, plane);
                    //Transform trans = transform;
                    doc.Objects.AddInstanceObject(instanceDefinition.Index, trans, attributes);
                }
            }
            else
            {
                foreach (Transform transform in transes)
                {
                    GeometryBase geoNew = ge.Duplicate();
                    geoNew.Transform(transform);
                    doc.Objects.Add(geoNew, attributes);
                }
            }
            doc.Views.Redraw();
        }
    }
}
