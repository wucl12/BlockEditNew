namespace PluginStats
{
    /// <summary>
    /// Bilingual user notice. Keep this text with the distributed plugin.
    /// </summary>
    public static class PluginStatsAgreement
    {
        public const int Version = 5;
        public const string EffectiveDate = "2026-12-30";
        public const string ContactEmail = "wucl12@foxmail.com";

        public const string NotificationZh =
            "作为个人开发者，我希望收集少量使用信息，用于改进插件。不同意即关闭本插件的联网功能，但不影响本地功能。\n\n你也可以从 https://github.com/wucl12/BlockEditNew 获取源代码，自行移除与服务器通信的相关代码后使用。";

        public const string NotificationEn =
            "As an individual developer, I would like to collect a small amount of usage information to improve the plug-in. Declining turns off the plug-in's network features without affecting local features.\n\nYou can also obtain the source code from https://github.com/wucl12/BlockEditNew and remove the server communication code yourself before use.";

        public const string TextZh =
            "BlockEditNew 使用统计与隐私说明（2026-12-30）\n" +
            "\n" +
            "本说明适用于 BlockEditNew 插件（以下简称“本插件”）。本插件由我（个人开发者）独立开发和维护。我重视你的隐私，并希望在本插件启用使用统计和更新检查之前，向你说明相关信息的处理方式。请在使用前阅读本说明；只有你明确同意后，本插件才会发起相关网络请求。\n" +
            "\n" +
            "一、适用范围\n" +
            "\n" +
            "本说明适用于本插件的使用统计、版本检查和公告功能。本插件的源代码以 MIT 许可证公开；有关联网行为和自行移除联网代码的方法，请参阅项目的开源说明。\n" +
            "\n" +
            "二、我收集哪些信息\n" +
            "\n" +
            "在你同意后，当你使用本插件功能时，我可能收集以下信息：\n" +
            "\n" +
            "- 功能使用情况：使用了哪些功能及使用次数（例如打开图块、保存、取消或运行某个工具）。功能通常以编号或名称标识；我不会发送你正在操作的对象、模型内容或具体参数；\n" +
            "- 插件与运行环境：本插件版本、Rhino 版本和操作系统平台（例如 Windows 或 macOS，以及处理器架构）；\n" +
            "- 安装标识：随机生成的安装编号，用于区分不同安装；以及为兼容旧版本而发送的设备标识，它由设备信息经不可逆哈希计算得到，我不会收到原始设备信息；\n" +
            "- 使用日期和批次标识：使用统计对应的本地日期，以及用于避免重复接收同一批数据的随机批次标识；\n" +
            "- 常规网络信息：服务器在提供和保护服务时可能自动收到 IP 地址、访问时间、请求路径和客户端类型等信息。这类信息与使用统计分开处理，仅用于安全、故障排查和服务运营，不用于识别你的个人身份。\n" +
            "\n" +
            "三、我如何使用信息\n" +
            "\n" +
            "我使用上述信息来了解功能使用情况、改进插件、确定修复和新功能的优先级、排查兼容性问题，以及维护服务的安全和稳定。我不会出售你的信息，也不会将其用于广告或与上述目的无关的用途。\n" +
            "\n" +
            "四、我不会收集哪些信息\n" +
            "\n" +
            "我不会收集你在本插件以外的任何 Rhino 使用记录或操作历史，也不会收集其他插件的使用或安装情况。我不会收集你的模型文件或其他文件内容，也不会收集文件名、图层名、几何数据、与使用统计无关的命令参数或 Windows 用户名。本插件不会收集你的 Rhino 或其他账号、密码、联系方式、许可证密钥、付费或账单信息、银行卡信息、通讯录、聊天记录、浏览历史、位置数据，也不会收集设备上其他应用或文件的内容。我不会通过使用统计主动识别你的个人身份。\n" +
            "\n" +
            "五、存储与保护\n" +
            "\n" +
            "使用统计通过 HTTPS 等加密连接传输，并存储在由我运营或委托的服务环境中。为提供、维护和保护服务，我可能使用云服务或其他技术服务提供商，具体服务商、部署地点和系统配置可能根据运营需要调整。我采取合理的技术和管理措施保护信息安全，例如访问控制、传输加密和安全检查；但任何网络传输或存储方式都无法保证绝对安全。\n" +
            "\n" +
            "六、共享与披露\n" +
            "\n" +
            "我不会以任何有偿或无偿方式出售、出租你的信息，也不会向无关第三方提供你的信息。仅在以下必要情形下，信息可能由相关方按本说明处理或披露：\n" +
            "\n" +
            "- 为运营、维护和保护服务，由云服务、安全或其他技术服务提供商按照我的指示处理必要信息；\n" +
            "- 根据法律法规、司法或行政机关的要求，或为保护我、用户或公众的合法权益所必需；\n" +
            "- 在合并、重组、资产转让或类似交易中，如涉及信息转移，我会要求接收方继续遵守本说明，或依法重新取得你的同意。\n" +
            "\n" +
            "我只在上述目的所必需的范围内共享信息，并要求相关接收方采取适当保护措施。经匿名化或汇总处理、无法识别个人身份的整体使用统计，可能作为宣传资料的一部分公开披露。\n" +
            "\n" +
            "七、保存期限\n" +
            "\n" +
            "我会在实现本说明所述目的所必需的期间内保存信息，并遵守适用法律的要求。当信息不再需要用于上述目的，或法律要求删除时，我会删除、匿名化或以其他方式使其不可用于识别个人。具体保存期限可能因数据类型、运营需要和法律要求而有所不同。\n" +
            "\n" +
            "八、你的选择与权利\n" +
            "\n" +
            "发送使用统计和检查更新都需要你明确同意。你可以点击「同意并继续」，也可以在关闭授权窗口时确认「同意并关闭」。即使你不同意，本插件的本地编辑功能仍可正常使用，不会被禁用。选择不同意即关闭本插件的联网功能：本插件不会再发送使用统计，也不会请求版本或公告信息，并且不会在每次进入图块或组编辑时重复询问；你的选择会保存在本机并持续生效。\n" +
            "\n" +
            "在适用法律规定的范围内，你可以请求查阅、更正或删除与你有关的信息，或反对、限制相关处理。由于我主要依靠随机安装编号和设备标识来区分记录，你可能需要提供这些标识，以便我找到相关记录。你可以通过本说明末尾的方式联系我。\n" +
            "\n" +
            "如希望撤回同意，你可以删除本机的同意状态文件，或按 MIT 许可证修改、移除本插件的联网代码。删除状态文件后，本插件会在下次启动时重新询问。撤回同意不影响撤回前基于同意已经进行的处理。我会在收到相关请求后一周内回复；在必要情况下，我可能先核实请求的真实性。\n" +
            "\n" +
            "九、本机保存、卸载与移除\n" +
            "\n" +
            "在本插件的同意与统计机制中，本机只保存以下状态，不保存功能使用次数：\n" +
            "\n" +
            "- usage-consent.state：位于 BlockEditNew 设置目录，保存本说明版本和你的选择（同意或不同意）；\n" +
            "- pluginstats.state：仅在同意后由插件创建或更新，保存随机安装编号和已展示的说明版本。\n" +
            "\n" +
            "Windows 上通常位于 %APPDATA%\\McNeel\\Rhinoceros\\BlockEditNew，macOS 上通常位于 ~/Library/Application Support/McNeel/Rhinoceros/BlockEditNew。\n" +
            "\n" +
            "使用次数仅保存在内存中。你当天首次使用某个功能时，插件会立即尝试发送；之后约每 15 分钟以及正常关闭 Rhino 时，会再次尝试发送。如果 Rhino 崩溃或被强制结束，尚未发送的计数可能丢失。\n" +
            "\n" +
            "卸载插件不会自动删除上述状态文件，你可以手动删除。删除 usage-consent.state 会重置本机选择；删除 pluginstats.state 后，如再次同意，插件会生成新的随机安装编号。\n" +
            "\n" +
            "本插件以 MIT 许可证开源；使用、修改和再分发时须保留版权声明和许可声明。你可以在遵守该许可证的前提下修改或移除与服务器通信的代码；具体步骤见项目的开源说明。\n" +
            "\n" +
            "十、检查更新与公告\n" +
            "\n" +
            "在你同意后，本插件还会通过加密连接读取项目网站上的公开更新信息，用于检查新版本和显示公告。该请求不携带安装编号、设备标识或使用统计。不同意时，本插件不会发起该请求。\n" +
            "\n" +
            "十一、说明更新与联系我\n" +
            "\n" +
            "随着插件功能、数据处理方式或法律要求的变化，我可能更新本说明。更新后的说明会随插件发布；如果协议版本发生变化，本插件会在下次启动时重新询问，并在必要时重新征得你的同意；生效日期显示在本说明标题中。如对本说明有任何疑问、意见或请求，请发送邮件至 wucl12@foxmail.com。";

        public const string TextEn =
            "BlockEditNew Usage Statistics and Privacy Notice (2026-12-30)\n" +
            "\n" +
            "This notice applies to the BlockEditNew plug-in (\"the plug-in\"). The plug-in is independently developed and maintained by me, an individual developer. I value your privacy and want to explain how information is handled before the plug-in enables usage statistics and update checks. Please read this notice before use; the plug-in makes network requests only after you give explicit consent.\n" +
            "\n" +
            "1. Scope\n" +
            "\n" +
            "This notice applies to the plug-in's usage statistics, version checks and notices. The plug-in's source code is available under the MIT License. For details about network behaviour and how to remove the network code yourself, please see the project's open-source documentation.\n" +
            "\n" +
            "2. Information I collect\n" +
            "\n" +
            "After you consent, when you use features of the plug-in, I may collect:\n" +
            "\n" +
            "- Feature usage: which features are used and how often (for example, opening a block, saving, cancelling or running a tool). Features are usually identified by a number or name; I do not send the objects you are working on, your model content or related parameters;\n" +
            "- Plug-in and environment: the version of the plug-in, the Rhino version and the operating-system platform (for example, Windows or macOS, and processor architecture);\n" +
            "- Installation identifiers: a randomly generated installation ID used to distinguish installations, and, for compatibility with earlier versions, a device identifier derived from device information through an irreversible hash. I do not receive the original device information;\n" +
            "- Date and batch identifiers: the local date associated with usage statistics, and a random batch identifier used to avoid storing the same batch more than once;\n" +
            "- Standard network information: when providing and protecting the service, the server may automatically receive information such as your IP address, access time, request path and client type. This information is handled separately from usage statistics and is used only for security, troubleshooting and service operations, not to identify you personally.\n" +
            "\n" +
            "3. How I use information\n" +
            "\n" +
            "I use this information to understand feature usage, improve the plug-in, prioritise fixes and new features, diagnose compatibility problems, and maintain the security and stability of the service. I do not sell your information, and I do not use it for advertising or for purposes unrelated to those described above.\n" +
            "\n" +
            "4. Information I do not collect\n" +
            "\n" +
            "I do not collect any Rhino usage records or operation history outside this plug-in, or the usage or installation details of other plug-ins. I do not collect your model files or other file contents, and I do not collect file names, layer names, geometry, command arguments unrelated to usage statistics, or your Windows user name. The plug-in does not collect your Rhino or other accounts, passwords, contact details, licence keys, payment or billing information, bank card details, contacts, chat history, browsing history or location data, and it does not collect data or file contents from other applications or files on your device. I do not use usage statistics to actively identify you personally.\n" +
            "\n" +
            "5. Storage and security\n" +
            "\n" +
            "Usage statistics are transmitted over encrypted connections such as HTTPS and stored in service environments operated by me or on my behalf. To provide, maintain and protect the service, I may use cloud services or other technology service providers; the specific providers, locations and configurations may change as operational needs evolve. I take reasonable technical and organisational measures to protect information, such as access controls, encryption in transit and security checks. However, no method of transmission over the internet or method of storage can guarantee absolute security.\n" +
            "\n" +
            "6. Sharing and disclosure\n" +
            "\n" +
            "I do not sell or rent your information for any consideration, paid or unpaid, and I do not provide it to unrelated third parties. Information may be processed or disclosed by relevant parties only in the following necessary circumstances, as described in this notice:\n" +
            "\n" +
            "- when necessary to operate, maintain and protect the service, cloud, security or other technology service providers process information in accordance with my instructions;\n" +
            "- when required by laws and regulations, judicial or administrative authorities, or when necessary to protect my rights, or the rights of users or the public;\n" +
            "- in connection with a merger, reorganisation, transfer of assets or similar transaction, where information is transferred, I will require the recipient to continue to comply with this notice or obtain your consent again as required by law.\n" +
            "\n" +
            "I share information only to the extent necessary for the purposes above and require relevant recipients to take appropriate protective measures. Aggregated usage statistics that have been anonymised or aggregated so that they cannot identify individuals may be publicly disclosed as part of promotional materials.\n" +
            "\n" +
            "7. Retention\n" +
            "\n" +
            "I retain information for as long as necessary to fulfil the purposes described in this notice and as required by applicable law. When information is no longer needed for those purposes, or when the law requires deletion, I will delete it, anonymise it or otherwise make it unavailable for identifying individuals. Actual retention periods may vary depending on the type of information, operational needs and legal requirements.\n" +
            "\n" +
            "8. Your choices and rights\n" +
            "\n" +
            "Sending usage statistics and checking for updates both require your explicit consent. You can click \"Agree and Continue\", or close the consent window and confirm \"Agree and Close\" in the prompt. Even if you decline, the plug-in's local editing features remain available and are not disabled. Declining turns off the plug-in's network features: the plug-in will not send usage statistics or make version or notice requests, and will not ask again every time you enter block or group editing; your choice is saved locally and remains in effect.\n" +
            "\n" +
            "To the extent provided by applicable law, you may request access to, correction or deletion of information relating to you, or object to or restrict its processing. Because I mainly use a random installation ID and a device identifier to distinguish records, you may need to provide those identifiers so that I can locate the relevant records. You can contact me using the details at the end of this notice.\n" +
            "\n" +
            "To withdraw your consent, you may delete the local consent state file or modify or remove the plug-in's network code under the MIT License. After the state file is deleted, the plug-in will ask again on the next launch. Withdrawing consent does not affect processing carried out on the basis of consent before the withdrawal. I will respond to relevant requests within one week of receipt; where necessary, I may first verify the authenticity of the request.\n" +
            "\n" +
            "9. Local storage, uninstallation and removal\n" +
            "\n" +
            "For the consent and statistics mechanisms, local storage contains only the following state, not feature usage counts:\n" +
            "\n" +
            "- usage-consent.state: in the BlockEditNew settings directory, storing the version of this notice and your choice (agree or decline);\n" +
            "- pluginstats.state: created or updated by the plug-in only after you agree, storing the random installation ID and the version of the notice shown.\n" +
            "\n" +
            "On Windows, the directory is usually %APPDATA%\\McNeel\\Rhinoceros\\BlockEditNew; on macOS, it is usually ~/Library/Application Support/McNeel/Rhinoceros/BlockEditNew.\n" +
            "\n" +
            "Usage counts are kept only in memory. On your first use of a feature on a given day, the plug-in attempts to send immediately; it then tries again about every 15 minutes and when Rhino closes normally. If Rhino crashes or is forcefully terminated, counts that have not yet been sent may be lost.\n" +
            "\n" +
            "Uninstalling the plug-in does not automatically delete these state files; you may delete them manually. Deleting usage-consent.state resets your choice on this computer; if you agree again after deleting pluginstats.state, the plug-in generates a new random installation ID.\n" +
            "\n" +
            "The plug-in is open source under the MIT License; the copyright notice and permission notice must be retained when using, modifying or redistributing it. You may modify or remove the server communication code in accordance with that licence; see the project's open-source documentation for details.\n" +
            "\n" +
            "10. Update checks and notices\n" +
            "\n" +
            "After you agree, the plug-in also reads public update information on the project website over an encrypted connection to check for new versions and display notices. That request does not include your installation ID, device identifier or usage statistics. If you decline, the plug-in makes no such request.\n" +
            "\n" +
            "11. Changes to this notice and contact\n" +
            "\n" +
            "I may update this notice as plug-in features, data practices or legal requirements change. An updated notice will be released with the plug-in; if the agreement version changes, the plug-in will ask again on the next launch and obtain your consent again where necessary; the effective date appears in the notice title. If you have any questions, comments or requests about this notice, please email wucl12@foxmail.com.";

    }
}