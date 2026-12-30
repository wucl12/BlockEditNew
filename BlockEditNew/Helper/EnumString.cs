/*
 * 文件：BlockEditNew/Helper/EnumString.cs
 * 职责：定义可标在枚举成员上的 EnumString 特性，并提供按特性文字取名的反射工具。
 * 全局位置：编辑记账相关枚举（Editor/Types/GetEditInfoResult、Editor/Types/EditType 等）在成员上挂 [EnumString("XX")]；ProcessObjectsControl 打印 Bug Error 时用 EnumString.Get 输出紧凑代号。
 * 关键概念：Text 是枚举成员的短代号；Get 按成员名或 [Flags] 组合值取显示文字。
 * 注意事项：依赖 System.Reflection 反射；命名空间是 BlockEditNew（不是 BlockEditNew.Helper），引用时无需 Helper 前缀。
 */
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace BlockEditNew
{

    /// <summary>
    /// 给枚举成员附加一段短显示文字的 Attribute，并提供静态查询方法；
    /// 用途是把 InEditInfo / GetEditInfoResult 这类记账枚举打印成便于读日志的代号。
    /// </summary>
    class EnumString : Attribute
    {
        /// <summary>该枚举成员对应的显示文字，通常是两字母代号（如 "NU"、"IS"）。</summary>
        public string Text { get; set; }
        /// <summary>构造特性并保存显示文字。</summary>
        /// <param name="text">要显示的文字。</param>
        public EnumString(string text)
        {
            Text = text;
        }

        /// <summary>
        /// 取枚举成员的显示文字：能按名字找到成员时返回其 Text（未标注则返回空串）；
        /// 找不到单个成员时按 [Flags] 语义遍历全部成员，把已置位且带 Text 的拼成 "A, B, " 形式返回。
        /// </summary>
        /// <remarks>组合值分支会保留末尾的 ", "；对非 [Flags] 枚举，HasFlag 仍按位判断。</remarks>
        public static string Get<T>(T en) where T : Enum
        {
            MemberInfo memberInfo = typeof(T).GetMember(en.ToString()).FirstOrDefault();
            if (memberInfo != null)
            {
                EnumString attr = memberInfo.GetCustomAttribute(typeof(EnumString), false) as EnumString;
                return attr?.Text ?? "";
            }
            else
            {
                string multi = "";
                foreach (T target in Enum.GetValues(typeof(T)))
                {
                    if (en.HasFlag(target))
                    {
                        MemberInfo memberInfo2 = typeof(T).GetMember(target.ToString()).FirstOrDefault();
                        if (memberInfo2 != null)
                        {
                            if (memberInfo2.GetCustomAttribute(typeof(EnumString), false) is EnumString attr
                                && (!string.IsNullOrEmpty(attr.Text)))
                                multi += attr.Text + ", ";
                        }
                    }
                }
                return multi;
            }
        }
    }
}
