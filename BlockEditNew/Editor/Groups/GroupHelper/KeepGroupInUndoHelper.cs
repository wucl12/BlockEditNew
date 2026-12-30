/*
 * 文件：BlockEditNew/Editor/Groups/GroupHelper/KeepGroupInUndoHelper.cs
 * 职责：在组编辑期间监听 Rhino 的 Undo/Redo，把因撤销而丢失组关系的物体重新挂回所属组，保证 Undo 之后组结构不消失。
 * 全局位置：GroupProcess 构造时创建为 KeepGroupInUndo；PerformInit/PerformInitFromCrash 调 RegisterEvent，CleanAtLastOrFail 调 UnRegisterEvent；订阅全局静态事件 Command.UndoRedo。
 * 关键概念：每次 Rhino 开始记录 Undo 时（e.IsBeginRecording）注入一个 CustomUndoEvent，在撤销末尾按 ProcessStack.AllGroupProcess 从深到浅恢复各层组的 InEdit 物体；m_ExpeledCommands 是允许触发该逻辑的命令白/黑名单。
 * 注意事项：Command.UndoRedo 是全局事件，必须成对注册/注销，否则跨文档残留订阅会误触发；列表顺序不可随意改动；源码 #warning 已注明所有组内 Undo 都会进入此回调且存在未查明的干扰。
 */
using System;
using System.Collections.Generic;
using System.Linq;
using BlockEditNew.Commands.EditorCommands;
using BlockEditNew.Editor.EditInfo;
using BlockEditNew.Editor.EditorHelper;
using BlockEditNew.Editor.Stacks;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;

namespace BlockEditNew.Editor.Groups.GroupHelper
{
    /// <summary>
    /// 组编辑的 Undo 护栏：Rhino 的 Undo 会连同 Attributes 一起回滚，可能把刚加入组的物体又踢出组；本类在每次撤销末尾把该回来的物体重新 AddToGroup。
    /// </summary>
    /// <remarks>生命周期与 GroupProcess 相同；只在当前进程是栈顶（CurrentProcessIndex == StackIndex）时才记录恢复事件。</remarks>
    class KeepGroupInUndoHelper
    {
        /// <summary>所属的组编辑事务，用于比对 StackIndex、取 DebugName 与文档对象。</summary>
        readonly GroupProcess m_Owner;
        /// <summary>绑定所属的 GroupProcess；构造函数体只保存引用。</summary>
        public KeepGroupInUndoHelper(GroupProcess owner)
        {
            m_Owner = owner;
        }
        /// <summary>订阅全局 Command.UndoRedo 事件；由 GroupProcess.PerformInit 与 PerformInitFromCrash 调用。</summary>
        /// <remarks>必须与 UnRegisterEvent 成对，否则进程退出后仍会收到撤销事件。</remarks>
        public void RegisterEvent()
        {
            Command.UndoRedo += Command_UndoRedo;
        }
        /// <summary>取消订阅 Command.UndoRedo；由 GroupProcess.CleanAtLastOrFail 在每次结束编辑时调用。</summary>
        public void UnRegisterEvent()
        {
            Command.UndoRedo -= Command_UndoRedo;
        }
#warning 需要注意，所有在Group中的 Undo 操作，都会触发这个Event。
        // 有时候会导致Customize Undo无法被唤起（比如FocusCommand in Group），所以我手动组织FocusCommand，然后 e.CommandId 就为空，会被排除在外，从而避免影响
        //但是不知道为啥。。。。
        /// <summary>
        /// 在 Rhino 开始记录一次 Undo 时，为「撤销结束时恢复组关系」登记一个自定义事件。
        /// </summary>
        /// <remarks>
        /// 只处理当前层在栈顶、且命令不在 m_ExpeledCommands 里的情况。
        /// 这些命令若不排除，会因 Undo/Redo 自身或只改视图/属性的命令而反复注入恢复事件，破坏 Undo/Redo 链。
        /// </remarks>
        private void Command_UndoRedo(object sender, UndoRedoEventArgs e)
        {
            if (e.IsBeginRecording && 
                ProcessStack.CurrentProcessIndex == m_Owner.StackIndex && (!m_ExpeledCommands.Contains(e.CommandId)))
            {
                // 将Undo和Redo命令过滤掉。。。。
                // 否则会导致UndoRedo无法生效
                // 这是命令刚刚开始的时候进行记录，
                // 在Undo最后进行调用

                // 叠加的Stack会过滤，但是需要增加每一级Stack的Undo

                GroupKeeper_AfterUndoEvent tag = new GroupKeeper_AfterUndoEvent(ProcessStack.AllGroupProcess, m_Owner.Doc);
                bool re = m_Owner.Doc.AddCustomUndoEvent($"Group_Event AfterUndo {m_Owner.DebugName}", tag.AfterUndo, tag);
//#if DEBUG
//                RhinoApp.WriteLine($"DebugOnly:  Record Group_Event {m_Owner.DebugName} AfterUndo {re}, Command Id = {e.CommandId}");
//#endif
            }
        }



        /// <summary>一次 Undo 记录对应的恢复凭据：保存当时仍然在编辑中的各层 GroupProcess 与文档，撤销末尾据此重建组关系。</summary>
        readonly struct GroupKeeper_AfterUndoEvent
        {
            readonly GroupProcess[] m_AllProcess;
            readonly RhinoDoc m_doc;
            /// <summary>快照当前所有组编辑层与文档；数组按栈序保存，恢复时反向遍历。</summary>
            public GroupKeeper_AfterUndoEvent(GroupProcess[] process, RhinoDoc doc)
            {
                m_AllProcess = process;
                m_doc = doc;
            }
            /// <summary>
            /// 撤销结束时回调：对每个仍比当前栈更深的组编辑层，把该层登记为 InEdit 的物体重新加入其组。
            /// </summary>
            /// <remarks>只恢复 StackIndex 大于当前层的进程；清 Redo 的代码出于嵌套组的稳定性考虑被刻意注释掉。</remarks>
            public void AfterUndo(object sender, CustomUndoEventArgs args)
            {
                //RhinoApp.WriteLine("After Undo Group Change");
                // 在Undo最后，检擦所有物体，如果是Group 的 InEdit 物体，则恢复Group的组内状态
                if (args.Tag is GroupKeeper_AfterUndoEvent keeper)
                {
                    int currentProcessIndex = ProcessStack.CurrentProcessIndex;

                    // 恢复组关系发生在 Undo 回调里，关闭录制，避免“撤销又被记成新的撤销”。
                    UndoHelper.WithoutUndoRecording(args.Document, () =>
                    {
                        foreach (GroupProcess process in keeper.m_AllProcess.Reverse())
                        {
                            if (currentProcessIndex < process.StackIndex)
                            {
                                keeper.RecoverGroupState(args.Document, currentProcessIndex, process.ProcessObjects.InEditObjects, process.GroupInfo.GroupIndex);
                            }
                        }
                    });
#if DEBUG
                    RhinoApp.WriteLine($"RecoverGroupState at undo");
#endif
                    // m_doc.ClearRedoRecords();
                    // 如果此时Redo，可能会产生 Group 结构的问题
                    // 比如 在 Nested 的 Group 中编辑，退出 Nested 后 Undo。再退出到全部，之后 Redo 就会出问题。最外层的 Group 结构会消失
                }
            }
            /// <summary>
            /// 恢复所有 inEditIds 物体的Group状态，并清楚EditInfo
            /// </summary> 
            void RecoverGroupState(RhinoDoc doc, int currentProcessIndex, IEnumerable<Guid> inEditObjectIds, int groupIndex)
            {
                foreach (Guid id in inEditObjectIds)
                {
                    RhinoObject obj = doc.Objects.FindId(id);
                    if (obj != null && !obj.IsDeleted && !obj.IsInstanceDefinitionGeometry)
                    {
                        obj.TrimNestedEditInfo(currentProcessIndex);
                        obj.Attributes.AddToGroup(groupIndex);
                        obj.CommitChanges();
                    }
                }
            }
        }

        /// <summary>
        /// 不触发组恢复逻辑的 Rhino 命令 GUID 集合：包含 Guid.Empty（命令刚启动、CommandId 尚不可用）以及大量只改显示/视图/查询/工作区状态的命令。
        /// </summary>
        /// <remarks>新增命令时如需排除，只能在末尾追加 GUID；不要删除或重排已有条目。</remarks>
        readonly static HashSet<Guid> m_ExpeledCommands =
    new HashSet<Guid>()
    {
                Guid.Empty,
                new Guid("596ecb35-7fcf-4fa7-8b0b-83c6c170a29f"), // CopyToClipboard：Rhino 自身会 begin 一条空记录；若这里再注入自定义事件，空记录会变成真记录，Ctrl+C 白占一步 Undo 并让 Redo 失效（2026-12-06 实测）

                new Guid("349fb97a-4e3d-42cf-8213-4e821103fa1f"), // ShowDirOff
                new Guid("33d8ecb6-9002-45d5-88ed-569bd8315446"), // ShowDir
                new Guid("00432774-0329-4ac6-8ddc-7eb2b8caaff0"), // ShowEndsOff
                new Guid("703e2a9a-54b3-4d4e-91f1-e78173b7f72a"), // ShowEnds
                new Guid("fb435138-d05c-4980-9ece-8189d9d85138"), // ZoomEnds
                new Guid("efc13811-3b7c-432f-a189-ddb2f12eaa18"), // SelEdgeLoop
                new Guid("8c2540d8-c5df-48f3-94cf-87d98b1d8ae3"), // SelEdgeRing
                new Guid("16817da1-31f9-4f9b-b7af-0ac9b81a21ec"), // SelFaceLoop
                new Guid("52acf138-b8b8-477d-a30a-fdf3befb1c55"), // PropertiesPage
                new Guid("09dc4e1a-3807-47f6-b4f1-03d62dbbb257"), // ImportAnnotationStyles
                new Guid("5bcc2c46-7fc9-48e3-8b8d-da7aeb2459d5"), // SetCurrentAnnotationStyle
                new Guid("b34febc5-5412-42f8-ba01-30cae80073c7"), // SetDisplayMode
                new Guid("74adada0-52d1-4b4e-ab78-d0c531c0274a"), // GumballScaleMode
                new Guid("be7bc3c0-c818-4ea8-8ff2-c3d749fd762c"), // Gumball
                new Guid("5a8e9531-a8b1-4f50-9fe5-6b8ad6ceb5d7"), // GumballAlignment
                new Guid("77d36da4-19f5-47d7-bf3f-b8e6f15056eb"), // GumballAutoReset
                new Guid("67a35416-60ac-40f7-8070-02d3a43734f7"), // GumballRelocate
                new Guid("dbfd7df4-19ad-4768-bbf4-97744a1510b1"), // GumballReset
                new Guid("ac0fdcea-c1f1-43c9-b322-b752042588e1"), // DisplayProperties
                new Guid("3cbd9aea-81f3-44fb-a883-b3242a0a599d"), // PopupMenu
                new Guid("f0e67255-adc8-4991-b7e5-024991689846"), // Help
                new Guid("1982efaf-e638-4a75-8e09-0ed1f39ae023"), // Pause
                new Guid("31fdb529-468b-4242-b36f-cad1bb824287"), // MultiPause
                new Guid("0ec501cf-a06a-4520-ba49-bc356bdb4fa9"), // Enter
                new Guid("fcd3a5ff-eb2a-4b7a-84f4-2b589e06f22e"), // EnterEnd
                new Guid("5d392474-9e59-4c63-ad9c-e345fdf12293"), // NoEcho
                new Guid("adca9486-b21f-43b4-8257-36798e6d5420"), // Echo
                new Guid("ddb31545-30dc-4c37-8f7c-9f6591ad8e0c"), // AddGuide
                new Guid("ab1792d6-4762-4fa8-a5d0-eed0a817d046"), // RemoveGuide
                new Guid("4b224107-87df-4723-8226-2937ae09771f"), // History
                new Guid("c5299f91-c4b6-4a38-af54-85170e0c89c5"), // HistoryPurge
                new Guid("30515024-c224-4408-b5d4-dade6b4dba06"), // SelObjectsWithHistory
                new Guid("d5b69f22-0981-417b-92f2-9ff84e0daedb"), // SelParents
                new Guid("cc07a7d8-b9e5-4776-85e4-51206800d5fe"), // SelChildren
                new Guid("ef0c2bc3-94da-403e-894d-f36b6ffe7cea"), // Redo
                new Guid("210866de-d204-4c27-8dd1-830e9a8f5a69"), // RedoMultiple
                new Guid("8179e01c-8574-42df-8eae-210abf0adcf9"), // Undo
                new Guid("dedf7212-5903-40df-b59f-795c9e783315"), // UndoMultiple
                new Guid("80f06ac7-55c5-4a0b-bc3e-3edbd951b042"), // UndoSelected
                new Guid("a200e6a0-f676-4acc-9e8b-00c1a1c27e05"), // ClearUndo
                new Guid("ec485406-4017-4187-9198-e1ac76858e22"), // CheckOutLicense
                new Guid("cc9d84ec-786d-490f-bbac-3bec22d05fc4"), // CheckInLicense
                new Guid("82e19d82-2b88-4afc-ad05-91ad1f5f7228"), // Domain
                new Guid("de69af30-3ebc-4929-bd4e-744416baf544"), // Curvature
                new Guid("66dbdb87-488e-4003-b02c-f67c5167d553"), // Radius
                new Guid("55b07290-cf0f-473c-aa13-358099edc7d8"), // Diameter
                new Guid("86ca8c0d-a070-40a9-a1c9-f4d0c05948f5"), // SystemInfo
                new Guid("16ca8c0d-a010-40a9-a119-f4d0c05948f5"), // ReportProblem
                new Guid("784a2f10-708a-4ac3-8510-2fe59ef8cc51"), // CommandHistory
                new Guid("1d987250-b277-4f5e-8623-6eace8219afc"), // CommandPrompt
                new Guid("53dbc080-aa9b-4e84-803c-a605f94a8bfe"), // DivideAlongCreases
                new Guid("3bdfdbf9-85c4-4416-b621-d951a7e213c4"), // Options
                new Guid("b86babd9-161a-4e8a-a66c-39f2ea1581a3"), // OptionsPage
                new Guid("65339bb9-0a86-45f6-80d6-bb65707a8ef0"), // DocumentPropertiesPage
                new Guid("a880e0e1-8e87-442b-a139-a3afe85768bc"), // Exit
                new Guid("af368be3-3b6e-4793-96be-b785a164af42"), // SetWorkingFolder
                new Guid("8c288482-ecb8-448b-a67a-494ae1b46a5e"), // ShowEdges
                new Guid("f9b81ee8-8fcf-4b57-b840-fcb06c12bcf2"), // ShowEdgesOff
                new Guid("fde5a3ad-b920-4315-b451-a5ac8fc7b191"), // Zebra
                new Guid("6c1f09bc-19a1-4476-b6dd-4b20b9255de8"), // ZebraOff
                new Guid("370f7383-f37e-4ff2-83e6-a36ef909f282"), // EMap
                new Guid("dbe53eb3-c4bf-4cc9-b7d6-bb4d0f26fe48"), // EMapOff
                new Guid("26e7b5c2-2cc6-40ec-96ec-59f430e09da6"), // DraftAngleAnalysisOff
                new Guid("5849539d-04d2-45a8-9195-65beed505ccf"), // CurvatureAnalysis
                new Guid("bf4ac0da-5887-4baf-a3ef-4b8995bf10dd"), // CurvatureAnalysisOff
                new Guid("b88862bd-6363-4c7a-a796-745c94e75d2f"), // ThicknessAnalysis
                new Guid("24a36a27-fcf6-4f36-ac38-3e8e5c0280da"), // ThicknessAnalysisOff
                new Guid("e7388403-48ee-4377-a3ff-24ea5f765cc9"), // Lasso
                new Guid("705f9939-84b4-426b-a1bf-d2a586d3fc93"), // SelCircular
                new Guid("56b2dc53-df70-4466-b0f5-933f56690970"), // SelBoundary
                new Guid("300e1649-4906-4cb8-a2df-b7941a419c62"), // SelBrush
                new Guid("6b06b9ad-0510-4c65-a56d-928da43718a1"), // SelFence
                new Guid("eea6f907-8dd1-4b4a-8d08-3483ed0a717c"), // SelBrushPoints
                new Guid("57fdb058-c33b-49e2-b9fe-e31bdcef1504"), // SelVolumeSphere
                new Guid("3e54af81-c288-404a-8847-ee7fabac7550"), // SelBox
                new Guid("00f94f05-8abd-4a33-bf60-016d1d9db9da"), // SelVolumePipe
                new Guid("fb03e0f1-03f3-4277-92d1-211fcea9753d"), // SelVolumeObject
                new Guid("85f8bfdf-abb0-4ea0-aa75-b1f0ee2ddfd7"), // Layer
                new Guid("7e270620-0567-42f1-811a-73afaf5b9fc2"), // OneLayerOff
                new Guid("a132ffb5-f6f2-46f4-b911-c6d82bc0e1f5"), // OneLayerOn
                new Guid("49687a86-6b6c-483b-9cbb-06974fece51b"), // ImportLayout
                new Guid("f4ef749f-6fe7-4391-9fc5-cc6260965764"), // Layout
                new Guid("fbfd289d-7741-4b2b-8c98-505613de5ac8"), // CopyLayout
                new Guid("e46d96cb-e823-4d86-8ce2-5304dd74bebe"), // LayoutProperties
                new Guid("0b661643-493f-4865-8d98-c502bc1b9347"), // Detail
                new Guid("0800b963-adb0-4b3f-bbd0-018fc28075ad"), // CopyViewportToDetail
                new Guid("2299b695-7c63-47d2-9e90-af269daa8301"), // CopyDetailToViewport
                new Guid("b0e65cc4-4572-443c-b053-830de8b8c958"), // Commands
                new Guid("85a4dbda-ad04-4673-bc01-85e961997fcf"), // Area
                new Guid("25f142cd-a79b-4d8d-9daa-e27db730619d"), // Volume
                new Guid("080f4d62-ef17-4193-ac7d-3012688ae15a"), // ClearAllMeshes
                new Guid("deff2b97-45fd-4ca2-9453-9d79aa185c5a"), // ClearAnalysisMeshes
                new Guid("df18efa5-42ef-4ae4-8b61-84fa5f6abd79"), // NamedCPlane
                new Guid("364ad3eb-cd47-415a-9b46-2026bae926f6"), // NamedView
                new Guid("89ac476d-1f0e-467e-a786-5d45836b12d4"), // Notes
                new Guid("99709485-0650-4e8b-a165-376d6c4bc54e"), // RotateView
                new Guid("7cda1cc0-e781-40e2-a08d-3613a06cb936"), // RotateCamera
                new Guid("f7439279-5aba-44c6-b86f-8aad31e94326"), // SetZoomExtentsBorder
                new Guid("18ba1b56-e753-4602-8dea-66ca3950a45e"), // Zoom1To1Calibrate
                new Guid("cf9f4813-93e2-4907-8e31-9639e8a2bede"), // Zoom
                new Guid("01dd56c2-ef09-4a94-8c9b-3bd96f66062c"), // TiltView
                new Guid("b6d35ba4-4163-494a-9b4d-e6513ead76f3"), // ZoomLens
                new Guid("c9e90c99-cce9-4d04-b633-992baa98ecd7"), // DollyZoom
                new Guid("c33b398f-80fc-4a49-a1d3-353d3c574a18"), // Cancel
                new Guid("0bf80f53-bd10-417b-b179-76db532db91f"), // Print
                new Guid("b18709bd-dae1-4b39-a8b5-d759f3c99a70"), // Properties
                new Guid("f7dbdc88-b6a6-4ff1-ab51-692e849053de"), // Render
                new Guid("2368dbf1-aef3-44fd-ba9a-cec84ea30e0a"), // RenderPreview
                new Guid("7ae57776-d34e-4491-9c05-cc28b82bf9b1"), // RenderWindow
                new Guid("5cd4a1bd-f7ec-4bb0-8133-247f895be72c"), // RenderInWindow
                new Guid("5f8dc4e0-2f1f-44aa-813c-4784f58e7f8a"), // RenderBlowup
                new Guid("f6b340e4-4773-45d5-826f-9712a4752092"), // RenderPreviewWindow
                new Guid("b1950030-0441-49a6-8375-f3d7295c7971"), // RenderPreviewInWindow
                new Guid("7fa61568-a96e-4fbc-8999-5929ce87064c"), // SetCurrentRenderPlugIn
                new Guid("f13fda01-f536-4f5c-a739-7e07d9c29009"), // CloseRenderWindow
                new Guid("f54c5410-346b-436c-916d-c0bf5962a541"), // CopyRenderWindowToClipboard
                new Guid("64adfffa-e1cb-4a7d-8a50-2fbcf674f177"), // SaveRenderWindowAs
                new Guid("732a1dfd-9a8f-4dd6-b721-96f5411cbf2f"), // SelAll
                new Guid("1f19f492-76de-4152-ade4-95f559a1489c"), // SelNone
                new Guid("e71aafaa-8a74-4545-8e20-0beed197fe79"), // SelLast
                new Guid("a96fc2fc-2f41-4ac9-b45d-411d2c165616"), // SelPrev
                new Guid("93144f04-694d-4318-ab4f-e82a78140bbc"), // Select
                new Guid("2bbb4873-6f1b-4511-b765-083b12e2723d"), // Invert
                new Guid("10d62dc5-918a-47ad-8c1e-18f4a417becf"), // SelLight
                new Guid("0f1983b4-750d-421b-8f5b-d8f4b23b6246"), // SelBlockInstance
                new Guid("cbae24c3-f329-4a03-a976-9ec71bcf799b"), // SelBadObjects
                new Guid("973c2d4b-5f7a-442d-9b83-b6ad991c6b1c"), // SelName
                new Guid("35f44a85-8333-4d8f-b0ea-6dcdf3fb5dc5"), // SelMaterialName
                new Guid("16026a22-46ff-423e-84fb-36a3e84b28c0"), // SelPt
                new Guid("66e6b95b-a35e-4187-b42e-38a14854a3bf"), // SelPtCloud
                new Guid("a5f969d0-7714-4537-ad7c-95eb0011616d"), // SelCrv
                new Guid("076ba25c-e84c-4010-8379-41aa2e53a3e5"), // SelSmall
                new Guid("62f0bef8-9d29-43d7-b280-298e6339c743"), // SelShortCrv
                new Guid("465d0142-432a-4688-ba76-a0f3725b1f88"), // SelOpenCrv
                new Guid("a8373b9c-589a-457b-b67f-01b9d6e92da5"), // SelClosedCrv
                new Guid("e4a305af-5cc1-436f-8d36-ec2e47561ad1"), // SelClosedSrf
                new Guid("8bf485be-3f61-4615-9df8-a71a98beefd0"), // SelOpenSrf
                new Guid("75d25ab5-8ff4-4c24-b429-4d7f248515f8"), // SelOpenPolysrf
                new Guid("cdf11974-bf99-41db-aba8-47cf98ae6031"), // SelClosedPolysrf
                new Guid("bd45f152-7e96-4404-b0ea-e131a4564cbc"), // SelTrimmedSrf
                new Guid("0d8b64b8-415d-4148-a041-0d46da153ce0"), // SelUntrimmedSrf
                new Guid("59b13ae5-4c33-4fda-a6f7-d60e4c982f93"), // SelPolyline
                new Guid("1e59d4fe-fdec-4cda-8755-e06beca653a7"), // SelLine
                new Guid("364ad7d7-7538-4c4f-896b-253caa53d658"), // SelSubDFriendlyCrv
                new Guid("2cc3ec7c-507b-4740-83e1-be9512221651"), // SelMesh
                new Guid("409d7951-89a4-4da6-b959-023a25adddca"), // SelOpenMesh
                new Guid("d8e7e3b0-6537-44ad-b489-ba902e540cec"), // SelClosedMesh
                new Guid("0882e8b7-181a-4aa5-a4ad-58f0bccb418a"), // SelSubD
                new Guid("78428672-b0fb-4515-8b82-2f73927192fe"), // SelOpenSubD
                new Guid("61dabef5-9298-4afd-a444-0434a4acb0ad"), // SelClosedSubD
                new Guid("0bc47584-e225-49b2-ad67-846abe95f135"), // SelFontUse
                new Guid("1bc828bd-a6a0-4f7b-892d-b0f023efaf04"), // SelDimOrdinate
                new Guid("4c52d093-7e10-441f-ae1d-ecbe6cef513c"), // SelDimAngular
                new Guid("1a12018f-6e47-4d15-b43b-913e94b8c6fb"), // SelDimLinear
                new Guid("a26e0ef5-052a-4a99-89f9-8f620f75807c"), // SelDimRadial
                new Guid("d499764f-f470-444e-912b-a149966040e9"), // SelDimCentermark
                new Guid("c6e0ad25-dc2b-4ea6-a446-d2be97fb50d6"), // SelDim
                new Guid("e2931848-0d3b-4193-9ac2-9cd204d8765f"), // SelDimOverride
                new Guid("35c37f1c-3fd5-4fd1-b927-17cc8816c658"), // SelDimTextOverride
                new Guid("982b80bc-2646-4bc5-a996-96bb68f3cfad"), // SelText
                new Guid("cdc09f93-0ba0-471e-92a6-167f6e8c572c"), // SelLeader
                new Guid("2cf17d71-87a2-48b3-b25c-55a92fdf69c8"), // SelClippingPlane
                new Guid("9d743086-b810-4689-a564-c7fdf7e9f167"), // SelSrf
                new Guid("c1539608-2dbe-486a-bdbf-e3cd1ed06d7a"), // SelExtrusion
                new Guid("281d581a-9b0f-4a0e-980f-b95fa052467b"), // SelPicture
                new Guid("3bb30d75-434b-409a-a020-1b04c56ad826"), // SelPolysrf
                new Guid("6b1781df-28fd-4c52-8d60-fa0b9929c99b"), // SelColor
                new Guid("1385f126-9053-438e-9198-30e2a7aa5b3d"), // SelLinetype
                new Guid("c09dd4cc-d2c5-4afd-9853-b04c99cb2b71"), // SelLayerNumber
                new Guid("26d826c5-03b3-4a6c-82a6-6f966fb67faf"), // SelLayer
                new Guid("bf0b9a05-f181-4525-b1f2-af836a2b886c"), // SelGroup
                new Guid("138bcaa3-9d16-40ae-aa51-6d0cebe41688"), // SelID
                new Guid("ecf2b0be-4edc-438e-ab94-2e8a239c52fa"), // SelBlockInstanceNamed
                new Guid("ba4ea786-2343-4f32-923e-0a63b25c6f26"), // SelMappingWidget
                new Guid("87705e1c-f53c-42ee-9188-932273319c24"), // SelWindow
                new Guid("e8baa0b5-7dca-41db-8e54-634617a4edd3"), // SelCrossing
                new Guid("a5c33fee-51fb-4975-a73e-15cba95fcb22"), // SelU
                new Guid("606c2de8-7b90-4c77-8b5d-2007df85b77f"), // SelV
                new Guid("b32f5d1c-44c5-4c6f-a231-dff3c02b0021"), // SelConnected
                new Guid("21510ad0-a857-4f22-9d2f-676948b60e6f"), // SelUV
                new Guid("ac5262cf-71e4-4f8b-be3c-1af99349c4d6"), // SelNakedMeshEdgePt
                new Guid("5e352d2d-4e7f-4753-8bb2-fe7f15e5bd76"), // SelDup
                new Guid("1a7b104e-3d96-431d-8242-586d98b17e3d"), // SelDupAll
                new Guid("4f31fa6c-7fa5-4a32-9b61-e7c24e21a45a"), // SelVisible
                new Guid("9f862e03-11de-4706-994e-6fb24b687e2c"), // SelChain
                new Guid("4d91a05c-99d7-466a-9448-04e2b9360670"), // SelDot
                new Guid("a69e2d4b-65d4-4e89-a2eb-89db12c9a117"), // SelHatch
                new Guid("5aef4142-1d47-497f-b210-5798f86d38ed"), // SelControlPoint
                new Guid("e8dd7474-a6fa-41a3-95e2-94f1916721d9"), // SelPlanarSrf
                new Guid("9336a06a-0924-4cb5-ab92-1c6532814867"), // SelPlanarCrv
                new Guid("ed63f08e-1110-40ef-b27f-25a420736fd5"), // SelDetail
                new Guid("3adf9c91-5a76-4bce-aa88-19af301fece8"), // SelSelfIntersectingCrv
                new Guid("cdd3e7fc-c929-4b07-ace9-1f040bb4b141"), // SetObjectName
                new Guid("3ef46489-ae9b-4264-9a23-215b16390fb2"), // Grid
                new Guid("9e656ebd-3523-4346-a54a-708604b58cb8"), // SetOrtho
                new Guid("98e50225-89d7-4e7f-90fb-9061b1e2d9cf"), // Ortho
                new Guid("9c1c97c6-71eb-4926-9246-0c49fa885cd8"), // OrthoAngle
                new Guid("431fa840-8dbb-48d1-9f24-c3d908cd083a"), // SetPlanar
                new Guid("80b96e1f-d63c-4231-8ffa-3e71280f4976"), // Planar
                new Guid("236576a8-ca96-4549-94f2-f06ae39cd30f"), // SetSnap
                new Guid("0d63081e-8f77-408e-b611-d243e86efa58"), // ShowOsnap
                new Guid("44f7a1e8-815d-41a8-8e3c-bc327c440399"), // DisableOsnap
                new Guid("75e62520-1878-43a2-9a64-2a4fabd2761c"), // SmartTrack
                new Guid("59be2804-4cbc-48dd-afab-e5efa9504eeb"), // ProjectOsnap
                new Guid("7e22daeb-3ae6-44f5-8b36-ce2fe6c5b981"), // Osnap
                new Guid("65e6591c-c155-49ca-acf6-5b9bc67c1064"), // Maximize
                new Guid("c096331a-64f7-4585-aa0a-23c77adca5f0"), // Minimize
                new Guid("d531ea17-2878-47d5-bd4c-de3cc8e232e8"), // Restore
                new Guid("2b5de5e8-dac0-4c4d-ad3a-4c6a541f99e7"), // CloseViewport
                new Guid("a3b75f81-58a2-4c73-98e0-fdefb935e2c5"), // OpenURL
                new Guid("1133c95b-f84b-48e6-ab20-383106415b3c"), // ScreenCaptureToFile
                new Guid("1530d16c-72ad-4f28-b47a-0529ef33c5dc"), // ScreenCaptureToClipboard
                new Guid("487f0021-0ab5-40ad-9102-184cba6a50e5"), // SetView
                new Guid("8cf7c875-e221-447a-bbbd-42e78b607f47"), // Plan
                new Guid("1772ec2c-e34c-4c92-add7-ea7cef1e224e"), // FlatShade
                new Guid("e6a539e0-6b90-4978-acd7-896b193da266"), // LockViewport
                new Guid("3a164142-2c06-4050-aac6-eb4679d294ac"), // 4View
                new Guid("fcb17983-15a4-4f47-8a69-711e4b81ab91"), // 3View
                new Guid("dfb1b040-92f3-4980-9d86-e73567ec0d54"), // SynchronizeViews
                new Guid("49a23bbb-6499-449b-aa5b-39f25bc24d60"), // SetRedrawOn
                new Guid("d949e120-c1f1-40ef-9942-0673aabf8973"), // SetRedrawOff
                new Guid("b548168e-588c-4de1-9b08-d980027cf685"), // PerspectiveAngle
                new Guid("85d0a2d2-0034-49c3-9f25-1245ae6da149"), // UndoView
                new Guid("b4cbc72f-4953-4366-9df3-0c5a21594d4e"), // RedoView
                new Guid("5890003f-8629-43df-9cbf-7f28baf60a8e"), // SetSpotlightToView
                new Guid("e5812872-2bf8-44cf-9e67-bbd3f78aa6d6"), // SetViewToSpotlight
                new Guid("8bcb2831-ce52-479b-a4d7-71e8a9f58501"), // MoveTargetToObjects
                new Guid("cd2ef810-2023-409f-b291-1a8fc6bdd8e9"), // OrientCameraToSrf
                new Guid("2a5eb0d1-d69b-4196-b5ac-d3d513d1fdec"), // BringViewportToTop
                new Guid("9bdf52b6-5917-4de1-b714-3aa3d659be17"), // PushViewportToBack
                new Guid("18e30c70-2169-42b3-8921-657bf28ab0fd"), // SetActiveViewport
                new Guid("17bb5ee8-8cab-45cb-9936-349cc3b69d30"), // MaxViewport
                new Guid("bfc38ec8-61f2-4009-9ec3-aa59fd8cbb06"), // NextViewport
                new Guid("34f4b4dc-fa8c-456e-8860-1722236e4f3f"), // NextOrthoViewport
                new Guid("052325cc-caae-4cc7-afd6-a6af03ca7777"), // NextPerspectiveViewport
                new Guid("ad47a1c3-d25a-494e-bae4-aad07e8ff7f4"), // NextViewportToTop
                new Guid("39710f6f-9d20-4873-ae1b-ce3faf0d1aa1"), // PrevViewport
                new Guid("2bb0bc40-5d3a-441a-8780-0155295d72b6"), // SetMaximizedViewport
                new Guid("7e446c6f-5650-41b3-ac63-3df557639c4b"), // SwapView
                new Guid("3c285771-ddf9-4825-b104-189229d9d535"), // ReadViewportsFromFile
                new Guid("3073b585-b2a3-4b20-be53-82fe978d75c1"), // ViewportProperties
                new Guid("ad0d34e7-0b02-4d86-a7f9-fdc616e47a2d"), // SplitViewportHorizontal
                new Guid("0fec741c-6677-4364-8fab-c41fd63fb945"), // SplitViewportVertical
                new Guid("d62f0852-79cc-4955-998f-38b38a1a7e3b"), // NewViewport
                new Guid("166ab0ec-52b9-4fb0-9fba-1da246f037eb"), // DragMode
                new Guid("6b64edc7-ed23-41de-97a1-b2ef326e999d"), // BackgroundBitmap
                new Guid("197209be-464b-41d6-aba1-a4be36734054"), // ToggleFloatingViewport
                new Guid("af631aa6-6ea7-4303-924b-c254a96c8c82"), // NewFloatingViewport
                new Guid("8fd1635b-c75d-4946-bcb8-035b68a433e1"), // ViewportTabs
                new Guid("04a30b7a-fef3-4fe6-bf8e-314576819c20"), // ZoomNaked
                new Guid("7b1f5e67-0d4d-4050-b162-0bfece948ed3"), // ZoomNonManifold
                new Guid("4a8420b3-f54a-4cf1-8458-3dd04635b54f"), // CommandHelp
                new Guid("8ab1adcc-bc9f-4dbb-8623-d1d57a40c506"), // PrintDisplay
                new Guid("b801654d-5fc0-4e33-a7f2-f14612bda9ff"), // Toolbar
                new Guid("9619b01b-41fd-4e68-800a-3ec7ae8ef368"), // ToolbarReset
                new Guid("7ef15b33-000c-3e53-8df0-b45537f1a7ee"), // PopupToolbar
                new Guid("181e983b-8d6b-3b27-bf21-068b411e4f9b"), // ShowToolbar
                new Guid("82b93b59-18dc-47b8-8d00-875173a561e1"), // Materials
                new Guid("93b7b6d8-6789-4e2f-ad9e-2f576fc68bd7"), // Environments
                new Guid("71b22954-c719-4196-9670-248d8cd41254"), // Textures
                new Guid("e4e7c0f9-0181-4987-92bb-a4d9f9807dfb"), // Libraries
                new Guid("27401324-cc53-47dd-848b-621d1b8ae78c"), // Lights
                new Guid("91a3301a-adde-445e-b664-9f9d215e87ac"), // Rendering
                new Guid("ed65ac51-c824-49ca-99d0-95ae04d9fa31"), // GroundPlane
                new Guid("6f5a7975-176f-4d37-b9da-64f4387c90cf"), // Sun
                new Guid("327c48df-ee1e-4d50-865a-2ae03ea23472"), // RenderReportMissingImageFiles
                new Guid("88ce1eae-69c5-4d4f-813b-7cf8b1099595"), // RenderReportImageFiles
                new Guid("b0c7c50d-382f-470c-b734-8ca99d43a803"), // UVEditor
                new Guid("237eb65e-a542-30b9-b187-f975fd6fb577"), // DocumentText
                new Guid("7a10d51c-8052-3ed4-a2d9-ba8524a72110"), // About
                new Guid("11c4a8e4-1338-3ded-ba6f-ced39ad96ca4"), // AboutRhino
                new Guid("0d5472e4-3e0f-36a3-8a33-e0c33b18fca4"), // Isolate
                new Guid("5e9a0fc8-ea85-391f-8b54-8b9152547a3f"), // Unisolate
                new Guid("fdf8c33e-d921-3899-8128-6366158e4d08"), // IsolateLock
                new Guid("c5937332-22c5-3e98-af63-720d43985b68"), // UnisolateLock
                new Guid("5dc486d3-20c3-38da-87d8-afce7a020c30"), // Login
                new Guid("c3d62076-ecc0-3e71-ac05-f4e8fdd08b27"), // Logout
                new Guid("f555e5fc-4b99-3b0c-bfb5-7af0edf09232"), // SelMeshEdges
                new Guid("00771e7b-e548-3cff-9ce4-2f15e9afea5a"), // SelConnectedMeshFaces
                new Guid("e14d4db6-2f84-3427-a17e-4d7626339654"), // SelMeshPart
                new Guid("f0085c18-1f23-34e9-94be-b6dcff7f7361"), // SelMeshFacesByDraftAngle
                new Guid("d75249f8-c993-30f1-b0d6-4729f5a3452d"), // SelMeshFacesByAspectRatio
                new Guid("bbdb4223-2177-3a5b-a9c6-67a6310122d7"), // SelMeshFacesByArea
                new Guid("19ed15b9-9854-3cbe-8a47-bc61ec8aa083"), // SelMeshFacesByEdgeLength
                new Guid("490b73ad-990c-3129-8d3e-b530fe365140"), // SelKey
                new Guid("75707b73-f392-31af-8157-874a2bc1f9c3"), // SelKeyValue
                new Guid("72babff3-3851-3e35-9778-ae3db1d576fe"), // SelValue
                new Guid("c8d8eb52-16cd-4da2-a903-b59314ab8e36"), // SelAnnotationStyle
                new Guid("83e031cf-df4d-4999-8e74-c9fb3b6abe3b"), // SelNonManifold
                new Guid("a06a5c45-0c0b-4664-8a1a-cb98f54cc5af"), // SelRenderColor
                new Guid("514c824a-de78-4c7c-8495-864498563a7c"), // ShowLayersInDetail
                new Guid("1878a46b-66ff-4a9a-bfa1-4e3da72fd2d5"), // ShowSelectedInDetail
                new Guid("6c7ce0f1-0676-4a0a-ba25-324cc1341f87"), // Isometric
                new Guid("cdca99ef-ef0f-4de3-85a7-c63cb2bd0f15"), // PlayAnimation
                new Guid("01dc4d43-8287-424b-8e6f-72a4e67bde55"), // ViewFirstFrame
                new Guid("1683d016-e18c-475b-bf04-3d119a7042cc"), // ViewLastFrame
                new Guid("2885f440-04bb-44db-947c-588e7afa5843"), // ViewPreviousFrame
                new Guid("4c469ee8-c86c-4360-af5e-399364c9548c"), // ViewNextFrame
                new Guid("3c6edf7c-fbd0-47ee-a399-2e977058e95b"), // ViewFrameNumber
                new Guid("fce04371-0752-46ba-a4da-0c6f62a24d61"), // LegacyRecordAnimation
                new Guid("66c3e01d-de14-43d9-b796-da7b7411e343"), // SetFlythroughAnimation
                new Guid("99c50cff-7c59-4f46-b3a9-b1fb70c3a343"), // SetOneDaySunAnimation
                new Guid("bbfb4e20-1e39-4047-8109-d953556a2441"), // SetPathAnimation
                new Guid("a768a27f-b022-4296-8549-fe87042cdf17"), // SetSeasonalSunAnimation
                new Guid("24e39b43-b4c1-44ac-8479-4cb1ab388ed5"), // SetTurntableAnimation
                new Guid("cce47239-ffd5-40ba-a086-6924ff58dbf5"), // Grasshopper
                new Guid("db1d5e65-716e-43e9-9474-8ad26ecd4061"), // GrasshopperLoadOneByOne
                new Guid("526aa213-7de4-47bb-ab16-19b64c187f57"), // GrasshopperIgnorePlugin
                new Guid("86c0c5e6-88ad-4c68-b884-d626e221111b"), // GrasshopperFolders
                new Guid("ab2d2aea-b69b-4503-9afd-754ad1c600af"), // GrasshopperDeveloperSettings
                new Guid("121253cf-403d-4970-8675-1b51ab2d87f9"), // GrasshopperGetSDKDocumentation
                new Guid("395f6d9e-5714-4e5d-b6b4-da3a9501d921"), // GrasshopperPluginList
                new Guid("58299bd4-9461-40c5-9764-cf01c13e0aae"), // GrasshopperPlayer
                new Guid("25a2572c-e7d8-46a8-b975-7bc5cb8d5d78"), // Calc
                new Guid("a18bf467-ac12-40f1-9de5-ea18bfc0e3b7"), // CalcRPN
                new Guid("cbd07e76-5db9-4712-b014-5632bbf8dbad"), // NamedPosition

                BlockCancelCommand.Instance.Id,
                BlockSaveCommand.Instance.Id,
                BlockRemoveCommand.Instance.Id,
                BlockAddCommand.Instance.Id,
    };
    }
}
