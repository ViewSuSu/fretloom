# Fretloom（弦迹）竞品调研与产品机会分析

> 调研日期：2026-12-20（UTC+8）｜调研范围：吉他/指弹学习、跟练与练习工具｜方法：官网、帮助中心、应用商店、独立评测与社区讨论｜文内编号对应文末参考文献

## 目录

1. [执行摘要](#1-执行摘要)
2. [研究方法与局限](#2-研究方法与局限)
3. [竞品速览与价格快照](#3-竞品速览与价格快照)
4. [逐个产品拆解](#4-逐个产品拆解)
5. [功能矩阵](#5-功能矩阵)
6. [用户痛点与机会缺口](#6-用户痛点与机会缺口)
7. [对 Fretloom 的产品设计建议](#7-对-fretloom-的产品设计建议)
8. [参考文献](#8-参考文献)

---

## 1. 执行摘要

1. **市场不缺内容，缺的是"指板内化"的闭环。** 综合平台在曲库、视频、实时反馈上高度内卷；指板与耳力在 Yousician 的 10 级路径里只是 5 级"Knowledge"支线，在 Fender Play 里几乎隐形，在 TrueFire 的 85,000 节课里被淹没。专项工具则把指板训练做成抽认卡，停在"认音名"，没有连接到音阶、和弦与真实乐曲。两端之间留出了一块明确的空地：**从"会照着 TAB 弹"到"知道自己在弹什么、离开谱也能找到音"的迁移训练**。
2. **目标用户的核心瓶颈是"中级平台期 + 指板失语"。** 他们会按形状、能照六线谱弹几首指弹，但叫不出音名、换把位就迷路、离开 TAB 找不到旋律、听不出自己弹的是什么。Pickup Music 把"intermediate plateau"写进核心定位，Guitar Chalk 评论区一位吉他教师的观察也指向同一件事："能弹片段，却不知道音在哪、是什么调"——这是产品机会，而不是内容缺口 [6][45]。
3. **实时听音反馈不是入场券，而是重资产。** Yousician、Rocksmith+、Fender Feedback Mode 都证明"听到你弹"很有吸引力，但它们同时背着设备麦克风/专用线缆、延迟调优、海量标注数据、曲目版权与在线服务的成本。Fender 的 Feedback Mode 仍是 Beta，UG 的听音 Practice Mode 只在 App 内，Rocksmith+ 要求永久联网且 Steam 英文评测"压倒性差评"[5][19][31][34]。Fretloom 不应在 P0 承诺复音识别，而应先用**客观题判分 + 录音回听 + 自评清单**构建轻反馈闭环，把单音麦克风校验放到 P2。
4. **最值得学的是"练习播放器的人体工学"。** Guitar Pro 8 的循环、相对速度、预备拍、轨道聚焦、可视化节拍器与音频轨；TrueFire 通过 Soundslice 实现的"同步谱 + 动态指板 + 慢放/循环/点谱跳转"；Fender Practice Session 的 50/75/100% 三档与多轨伴奏。这些是"把一段音乐练会"的底层操作，Fretloom 的跟练播放器应达到同等顺手程度，而不是只做"播放示范"。
5. **综合平台把"指板/耳训"当配菜，专项工具把"指板/耳训"当孤岛。** 前者证明用户愿意为结构化学习付费，后者证明用户确实会为单点能力单独下载 App（Functional Ear Trainer 1M+ 下载、4.8 星；Fretboard Learn 100K+ 下载）[41][42]。谁把"听到 → 在指板上找到 → 弹出来 → 放进音乐"合成一个动作，谁就拿到了差异化的训练范式。
6. **游戏化要克制，"进步的证据"比"星星"更持久。** Yousician 的实时反馈与升级循环对习惯养成有效，但 Guitar World 也批评其视觉像儿童玩具、只适合初学者、菜单初看混乱 [12]。Fretloom 的成人用户更需要热力图、弱项收敛曲线、周报、完整曲目录音这类"能力证据"，而不是无限徽章。
7. **指弹是尚未被认真服务的细分。** Chordify、UG 以和弦进行或六线谱为主，Yousician 只把 fingerpicking 当技巧之一，Fender Play 偏弹唱/拨片，TrueFire 虽有指弹课但淹没在大目录里。围绕 Travis 交替低音、p/m/i/a 右手指法、旋律 + 低音 + 内声部、DADGAD/开放调弦、泛音与留白的结构化产品仍然稀缺。Fretloom 现有的《指纹》《微光》《山谷回声》等原创练习曲方向正确。
8. **一句话定位：Fretloom 弦迹不是"另一个曲库"或"另一个听音打分器"，而是面向"会弹一点、但指板不熟"的成人指弹玩家的"指板母语训练器"**——用指板地图把音名、耳力、音阶/和弦内音与原创短练习曲串成 10–15 分钟可完成的日课，本地优先、离线可用、进度可导出。

---

## 2. 研究方法与局限

**时间与方法。** 调研于 2026-12-20（UTC+8）完成。`web_search` 工具不可用（服务端请求失败），改用 DuckDuckGo Lite 检索线索，再用 Playwright 无头 Chromium 直接访问官网、帮助中心、Google Play/Steam 商店、独立评测与社区帖子，抓取正文后人工核对。共整理 **46 条参考文献**，其中官网与帮助中心占多数，价格均以抓取日页面为准；应用评分、下载量、评测结论也标注为当日快照。

**来源选择。** 一手来源包括：Fender Play 官网与帮助中心、Yousician 官网与 Support、Guitar Pro 官网与版本更新页、Ultimate Guitar Help Center、JustinGuitar 官网与 App 页、TrueFire 定价页与帮助中心、Ubisoft Rocksmith+ 页面与帮助中心、Chordify Support、GuitarTuna 官网与 FAQ、Google Play 上的 Functional Ear Trainer / Fretboard Learn、musictheory.net、Fretonomy、Pickup Music、SmartChords。二手来源以 Guitar World 与 Guitar Chalk 的 2026 年更新评测为主，用于交叉验证功能边界与不足；Reddit 仅用于核实 Rocksmith+ 是否保留 Session Mode 这一具体问题 [35]。

**局限，请在使用结论时一并考虑：**

- **未付费实测。** 本次是桌面研究（desk research），没有订阅账号并逐项体验，功能判断来自公开材料；版本更新、地区差异、A/B 测试都可能造成偏差。
- **价格是快照且多为促销价。** Fender Play、Yousician、TrueFire、GuitarTuna 抓取时均处于节日促销；Ultimate Guitar 的价格随平台（网页/App）、地区与促销浮动，评测也记录了用户对自动续费与涨价的争议 [20]。文中所有价格都只用于横向量级比较，不应视为长期报价。
- **部分页面不可直抓。** Chordify 主站、Yousician 首页初访、Fender 部分页面触发 Cloudflare/403；改用其帮助中心、官方 FAQ 与独立评测交叉验证。Songsterr 明确拒绝自动访问，未纳入本次调研。
- **矩阵中的"○"表示"未见或未核实"，不是"确定没有"。** 尤其是综合平台的节拍器、耳训、离线等次要功能，官网未必完整列出。
- **音频识别准确率、延迟、真实学习效果未实测。** 涉及"实时反馈"的判断，主要基于产品机制、硬件要求、评测与商店口碑，而非实验室对比。
- **英文来源为主。** 中文用户的实际支付、网络与内容偏好差异，需要后续本地用户访谈补充。

---

## 3. 竞品速览与价格快照

### 3.1 竞品速览表

| 产品 | 定位 | 核心强项 | 跨端 | 商业模式 | 对 Fretloom 的启示 |
|---|---|---|---|---|---|
| **Fender Play** | 初学者/早期中级，歌曲驱动的视频课程 | 7 级路径、1000+ 歌曲、4K 多机位、Practice Session、Feedback Mode（Beta） | Web、iPhone/iPad、Android，进度同步 | 订阅：$19.99/月或 $149.99/年 | 歌曲驱动 + 清晰路径；指板与乐理偏薄，正是空档 |
| **Yousician** | 大众游戏化学琴，覆盖 5 种乐器 | 实时听音反馈、移动指板、10 级主题路径、星星/挑战、耳训 | iOS、Android、macOS、Windows | 订阅：Premium / Premium+ / Family | 反馈与习惯养成强；审美低龄、深度有限 |
| **Guitar Pro 8** | 制谱/读谱/练习播放器 | 循环、相对速度、节拍器、音阶/和弦库、虚拟乐器、音频轨、RSE 音色 | Windows/macOS + iOS/Android 伴侣 | 买断 $69.95；mySongBook 另订 | 练习播放器标杆；无课程、无演奏反馈 |
| **Ultimate Guitar** | 最大 UGC 曲谱库 + Pro 工具 | 200 万+ 谱、互动谱、变调/循环/指板视图、Practice Mode（ML） | Web、iOS、Android | 订阅 Pro（网页 $99.99/年；App 更低），多档服务 | 曲库 + 工具；质量、价格与信任是坑 |
| **JustinGuitar** | 免费体系化吉他课程 | 1,353 节免费课、806 首歌曲教程、Grade 1–7、Practice Assistant、社区 | Web + iOS/Android App | 网站免费为主；App/工具另付费 | 免费建立信任；练习计时 + 统计值得学 |
| **TrueFire** | 大师课/视频课程库 | 85,000+ 课、400+ 教师、30,000+ Jam、Soundslice 同步谱 + 动态指板、5 级路径 | Web + Win/Mac/Linux/iOS/Android | All Access 订阅（促销 $99/年） | 同步谱 + 指板是黄金标准；大而全导致选择瘫痪 |
| **Rocksmith+** | 实时听音 + 游戏化的歌曲练习 | 逐音反馈、自适应难度、Riff Repeater、技能档案、互动课与乐谱 | PC、PlayStation、iOS、Android，跨端进度 | 免费 20 首；订阅约 $99.99/年 | 反馈 + 自适应强；硬件、延迟、联网、曲库是重负 |
| **Chordify** | 歌曲 → 和弦识别 | 任意 YouTube/上传音频 → 实时和弦；变调、变调夹、循环、变速 | Web、iOS、Android | Basic / Premium / Premium Plus，约 $24–$54/年 | 降低"弹歌"门槛；无旋律、指弹与演奏反馈 |
| **GuitarTuna** | 调音器入口的全能工具箱 | 100M+ 下载、111 种调弦、和弦库、和弦游戏、耳训、节拍器、歌曲 | Web、iOS、Android | Tools / Play / Unlimited 三档 | 免费工具引流；功能分档与口径需警惕 |
| **Functional Ear Trainer** | 功能耳训 | 调性内音级听辨、每日 10 分钟、可自定义音集 | Android（社区提及 iOS/桌面版） | 免费 + 内购 | 单点极强；缺"听到 → 在指板上找到" |
| **Fretboard Learn** | 指板音名训练 | 5 种模式（识别/定位/全找/闪卡/探索）、22 品、多乐器与调弦 | iOS、Android | 免费 + 广告 | 最接近"寻音挑战"；品位数字会成为拐杖 |
| **Tenuto** | 乐理/耳训练习册 | 24 项练习 + 6 个计算器、可定制、Challenge、离线、进度报告 | iPhone/iPad | 买断 | 离线 + 可配置 + 报告，契合本地优先 |
| **Fretonomy** | 指板全能训练箱 | 1000+ 音阶、9 种乐器、真琴收音、自动模式、进行/六线谱生成器 | iOS、Android | 免费 + 内购 | 广度惊人但缺路径；"真琴模式"可借鉴 |
| **Pickup Music** | 结构化进阶 + 人工反馈 | 6 级路径、每日练习、现场乐队伴奏、1v1 视频反馈 | Web、平板、手机，进度同步 | 约 $239/年，60 天退款 | 直面"中级平台期"；路径 + 完整作品可借鉴 |

### 3.2 价格快照（2026-12-20 抓取，仅作量级参考）

| 产品 | 抓取到的价格 | 备注 |
|---|---|---|
| Fender Play | $19.99/月；$149.99/年（折合 $12.50/月，账单年付）[2] | 年付另享 Fender 器材 10% 折扣；Guitar World 提到年付读者折扣 [5] |
| Yousician | Premium+ 节日价 12 个月 **$89.90**，续费 $159.99；页面标示对比价 $359.88 [11] | Guitar World 记录个人年费 $139.99、家庭 $209.99 [12]；以结算页为准 |
| Guitar Pro 8 | $69.95 买断；升级 $34.95 [15] | 7 天试用；8.x 免费更新；最多 5 台电脑 |
| Ultimate Guitar Pro | 网页 $9.99/月、$99.99/年；iOS App 内 $39.99–$59.99/年（2026-11 评测）[20] | 价格随平台、地区、促销大幅波动 |
| JustinGuitar | 网站课程与 Practice Assistant 免费；Lessons & Songs App 为独立付费产品 [23][25] | App 内购价格以 App Store / Google Play 为准 |
| TrueFire | 官网促销 All Access $99/年（$8.25/月；常规折合 $20.83/月）[26]；Guitar World 记录常规 $249/年、$29/月 [29] | 7 天试用；All Access 为流媒体，不含离线买断 |
| Rocksmith+ | 免费版含课程 + 20 首歌；Guitar World 记录 $14.99/月、$39.99/季、$99.99/年 [34] | 另需 Real Tone Cable（约 $28/£22）或兼容音频接口/手机麦克风 [32][34] |
| Chordify | Basic $24/年、Premium $42/年、Premium Plus $54/年（评测，2026-12）[37] | 免费版每天约 4 首；月付约 $4/$8 |
| GuitarTuna | 节日首年 Tools $23.99、Play $35.99、Unlimited $109.99；次年 $29.99 / $39.99 / $139.99 [39] | 促销价；官网不同页面对曲库数量口径不一 [38][40] |
| Pickup Music | 官网 FAQ 称会员 $239/年 [45] | 提供免费学习计划与 60 天退款 |

---

## 4. 逐个产品拆解

### 4.1 Fender Play：把"第一首歌"做到极致，但指板仍是背景

**功能与体验。** Fender Play 面向吉他、贝斯、尤克里里的初学者与早期中级玩家，官方强调 7 级路径、数千节课、1000+ 热门歌曲与"个性化路径"[1][2]。课程从持琴、调音、和弦一路到五声音阶、推弦、双音与琶音；视频为 4K 多机位，带 TAB、和弦图与部分 Fender 音箱预设 [2][5]。Practice Session 把跟练做得很完整：自动滚动 TAB、内置节拍器、2 小节预备拍、50%/75%/100% 三档速度、可按乐器静音的多轨伴奏；技能/RIFF 课还有单轨 Practice Track [3]。Feedback Mode 通过设备麦克风（网页端需浏览器授权，移动端需 App 麦克风权限）给出音准、节奏与完成度分数，并在 TAB 上标出问题位置，用户可反复刷高分 [3][4][5]。Web、iPhone/iPad、Android 的进度互通 [5]。

**不足与边界。** Guitar World 仍把它定位为"新手与早期中级"，并指出 Feedback Mode 还是 Beta、只给分数不解释"为什么错"、视频没有五线谱、变速仅三档、跨风格路径会重复基础内容 [5]。Guitar Chalk 的批评更尖锐：重应用、轻理论与指板基础，进阶和乐理内容不足；评论区一位自称有 20 余年教学经历的吉他教师写道，很多学生会"照片段弹"，却不知道指板上的音、也说不清调性 [6]。这些评价未必代表全部用户，但指出了一个共性：**"弹对"不等于"知道自己在弹什么"**。

**对 Fretloom 的启示。** 歌曲动机 + 短课 + 伴奏 + 即时正反馈是经过验证的留存公式，值得学的是"每节课都很快落到一首歌/一个 riff"的产品节奏。Fretloom 不应再补一套"视频课"，而应把"音名—位置—音阶—乐曲"的因果讲清楚；若做反馈，先做**可解释的反馈**（错在哪、为什么、下一遍练什么），而不是只给一个分数。

### 4.2 Yousician：游戏化与实时反馈的标杆，也是"深度天花板"的样本

**功能与体验。** Yousician 覆盖吉他、贝斯、尤克里里、钢琴、人声，核心是"真琴 + 设备麦克风 + 实时听音反馈"[7][8]。官网称 2000+ 歌曲、9000+ 节课，吉他页又称 10,000+ 歌曲与课程——口径不同，引用时需谨慎 [7][8]。练习时，移动指板与音符轨道随节拍推进，漏音或抢拍会被即时提示，星星、分数、挑战与升级构成游戏循环 [12]。路径分 10 个演奏等级，按 Melody/Riffs/Lead、Chord & Rhythm、Knowledge 三类主题组织；Knowledge 主题 5 级，含音乐字母、指板、调与八度，并配有 Ear trainers；任务由歌曲、视频与 trainer 组成，路径开放可跳级，但需逐项完成任务 [10]。订阅分 Premium、Premium+ Personal、Premium+ Family，均含 5 种乐器与不限课程 [9]。

**不足与边界。** Guitar World 认为它"只适合初学者"，10 级后不够深；视觉风格对成人可能过于低龄，初次进入菜单略混乱，视频缺少多机位，热门歌多为简化版 [12]。实时反馈依赖麦克风与环境噪声，准确率与延迟是长期工程问题（本次未实测）。

**对 Fretloom 的启示。** ① Knowledge 主题证明指板与耳训可以嵌入路径，但在 Yousician 里只是 10 级中的配角——Fretloom 可以把它变成主线；② 游戏化有效，但"星星/连击"容易让成人用户觉得被哄小孩，应以"可见的能力增长"替代；③ 麦克风识别是重投入，不应作为 Fretloom 的 P0 承诺。

### 4.3 Guitar Pro 8：练习播放器的"工业标准"

**功能与体验。** Guitar Pro 是制谱/读谱/播放一体化软件，覆盖吉他、贝斯、鼓、钢琴、尤克里里等；以 Windows/macOS 为主，另有 iOS/Android 伴侣应用 [13]。Guitar Pro 8 买断 $69.95，升级 $34.95，含 8.x 更新、5 台电脑授权、200 个 RSE 音色库、80 种效果器/音箱模拟与 13 种语言（含简体中文）[15]。它的核心是"练习播放器"：循环段落、相对速度/固定速度、逐步加速、节拍器与可视化节拍器、倒计时、轨道 Focus/Unfocus、忽略谱面速度变化；GP8 新增音频轨（可跟歌曲/伴奏同步，支持相对速度与降调）、音阶图（3–10 弦、24 品）、踏板效果链、每音符时长/偏移/力度、鼓组混音、命令面板等 [13][14]。另有和弦库、音阶库、调音器、虚拟乐器与 mySongBook 曲谱订阅 [13][14]。

**不足与边界。** 它是"工具"而非"老师"：没有课程、没有练习计划、没有对你演奏的判断；要发挥价值，用户得自己找谱、自己诊断问题；移动端是伴侣而非完整替代；mySongBook 需另订阅 [13]。

**对 Fretloom 的启示。** Fretloom 的跟练播放器应达到 Guitar Pro 的"练习人体工学"下限：**连续速度滑杆、A–B 循环、预备拍、分声部/分轨、节拍器、当前音符与指法高亮**；同时用"一曲一概念 + 步骤 + 自检"补上 GP 缺失的教学层。GP 的"音阶图/和弦库"也说明：把音阶与和弦直接画在指板上，比纯文字定义有效得多。GP8 支持简谱（jiǎnpǔ）与中文界面，也提醒我们中文用户对"唱名/简谱"的熟悉度是本地化机会。

### 4.4 Ultimate Guitar：最大的曲库，最典型的"规模后遗症"

**功能与体验。** Ultimate Guitar 是全球最大的用户生成曲谱/和弦库（200 万+ 谱、80 万+ 歌曲），叠加 Pro 互动谱与工具 [16][19]。Pro 含官方互动谱、循环、变速（最快 150%）、伴奏、变调、节拍器、倒计时、五线谱/六线谱切换、指板视图、左手模式、简化和弦等 [17][18]。Tab tools 把"音高（只改回放音频，±5 半音，不改变指法）"与"变调（改和弦与指法）"区分开，解决异调弦/降半音歌曲的实际问题 [17]。官方和弦谱可简化复杂和弦、自动滚动并同步 YouTube 原曲；Pro 另有 22 节入门课、1500+ 课程、2000+ 歌本，以及仅在 App 内提供的 Practice Mode（机器学习听音，给音准/节奏反馈）[18][19]。

**不足与边界。** 用户上传谱质量参差；Pro 只是"部分功能"——Practice Mode、课程、Sing、歌本各自分层；网页年费 $99.99，App 内 $39.99–$59.99，价格随平台、地区与促销大幅波动；评测与评论中充斥对涨价、自动续费、隐藏价格的不满；回放是 MIDI 音色，不是原曲；听音反馈仅在 App [19][20]。

**对 Fretloom 的启示。** ①"变调 vs 音高"的区分值得直接学习；②"简化和弦"降低了第一遍弹下来的门槛；③曲库不是护城河而是信任负担——质量、版权与定价透明度决定口碑。Fretloom 应以精选、原创、可解释的短曲库取胜，并把价格与续费规则说清楚。

### 4.5 JustinGuitar：免费体系化课程的信任标杆

**功能与体验。** Justin Sandercoe 主理的免费体系化课程：官网显示 1,136,727 名注册学生、1,353 节免费课、806 首歌曲教程，Grade 1–7（Beginner 1–3、Intermediate 4–6、Advanced 7）[21]。另有 Playground、Community、Clubs、Chord Library、Metronome、Tempo Calculator 等 [21]。My Practice Assistant 免费（登录后），可编排练习 routine、计时、统计、内置节拍器并记录进步 [22]。Strumming Machine 可跟练或自编扫弦型；另有 Note Trainer、Ear Trainer、Time Trainer 等工具把训练拆成可执行单元 [22][23]。Lessons & Songs App 是卡拉 OK 式跟练，含数百首歌、独家视频、调音器、和弦变换追踪器与扫弦助手 [23][24]。

**不足与边界。** Guitar Chalk 2026 年评测称其为"最好的免费选项"，但进阶与风格覆盖有限（单一老师，金属/硬摇滚少）；老视频分辨率低；移动 App 需付费；网站播放器是 YouTube 嵌入，缺实时反馈；进度追踪需登录 [25]。

**对 Fretloom 的启示。** ① 免费高质内容 + 可选付费工具，是最强的信任策略；②"练习助手"（routine + 计时 + 统计 + 节拍器）成本低、价值高，Fretloom 的学习档案可以做得更细（弱项、周报、连续记录）；③ 单一教师视角是天花板，Fretloom 若走"方法 + 原创曲目"路线，应明确自己的教学法，而非追求风格全覆盖。

### 4.6 TrueFire：大师课与 Jam 的宝库，也是"选择瘫痪"的样本

**功能与体验。** 以大师课/视频课程为核心的综合吉他学习库：400+ 教师、85,000+ 视频课、1,900+ 课程、30,000+ Jam 伴奏、55,000+ 与视频同步的互动谱 [26][27]。All Access 订阅（官网 2026-12-20 促销 $99/年，常规折合 $20.83/月；Guitar World 记录常规 $249/年）[26][29]，涵盖课程、歌曲课、In the Jams、多轨 Jam、Jam Packs、Guitar Methods 与学习路径 [28]。学习路径分 5 级（beginner → late beginner → intermediate → late intermediate → advanced），每级 4–10 门课并推荐补充课程；Soundslice 把五线谱/TAB 与教师演奏同步，带动态指板图，可慢放、循环、点谱跳转；多机位视频；Jam 轨道含多轨分轨；练习日志与进度追踪；Web + Win/Mac/Linux/iOS/Android 同步 [27][29]。

**不足与边界。** Guitar World 直言对初学者"令人不知所措"；歌曲库约 400 首、选曲偏门；部分 Jam Pack 与 premium channel 需额外付费；All Access 是流媒体，取消后失去访问（单课买断可离线）[29]。

**对 Fretloom 的启示。** ①"同步谱 + 动态指板 + 循环慢放"是跟练体验的黄金标准；②"5 级路径 + 每级多课 + 推荐补充"给进阶者清晰的下一步；③ 内容越多越需要"今天练什么"的决策层——Fretloom 可以反其道而行：少而精、以练习任务为中心，而不是以课程目录为中心。

### 4.7 Rocksmith+：最像"私人教练"的机制，最重的商业模型

**功能与体验。** 把"听音识别 + 游戏化"做成订阅服务的吉他/贝斯/钢琴学习平台：实时分析每个音并给即时反馈，自适应难度在卡顿时变简单、熟练后加难；含 Riff Repeater、Practice Presets、Skills Profiles、互动视频课与乐谱 [30][31]。覆盖 PC、PlayStation、iOS、Android，同一账号跨端续进度 [30]。接入方式多样：Real Tone Cable、音频接口、手机麦克风（Rocksmith Tuner/Connect App，适合原声吉他或接音箱的琴）[32][33]。

**不足与边界。** Guitar World 批评其曲库"号称 6,000 首，但缺少大牌与初学者必弹曲目"，定位在"游戏"与"学习平台"之间摇摆；Real Tone Cable 另购（约 $28/£22）；有延迟需调缓冲区；App 当时并非全球可用 [34]。Steam 页面要求"永久联网"，且截至 2026-12-20 的英文评测为"Overwhelmingly Negative"（1,446 篇）、近期"Mostly Negative"（28 篇）[31]。Rocksmith 2014 的 Session Mode（与智能乐队即兴）在 Rocksmith+ 上线初期并未延续，社区当时只能用和弦谱部分替代 [35]。

**对 Fretloom 的启示。** ① 实时反馈 + 自适应难度确有价值，但依赖硬件、延迟调优、在线服务与大额版权，属于重资产；②"即兴/无琴模式"不是刚需——用户更在意"喜欢的歌能弹、能进步"；③ Fretloom 的"自适应"可以先用低成本方式实现：基于寻音/耳训/跟练完成度的题目难度与弱项推荐，而不是音频识别。

### 4.8 Chordify 与 GuitarTuna：两个"入口级"工具

**Chordify** 把 YouTube 视频或上传音频自动转成同步和弦谱，适合弹唱、节奏吉他、尤克里里与钢琴 [37]。免费版仅能播放、重来与简化和弦，每天约 4 首；Premium 增加变调、变调夹、和弦/歌曲音量、变速、循环、MIDI、打印、歌单、上传、预备拍；Premium Plus 再加调音器、鼓点节拍器、和弦训练器与实时和弦识别 [36][37]。评测认为它"把任何歌变成和弦进行"的能力很强，但教育广度有限、无旋律/指法/演奏反馈，自动识别在复杂歌曲上会错位 [37]。

**GuitarTuna** 以免费调音器为入口，长成全能工具：100M+ 下载、111 种调弦/15 种乐器、和弦库（指法、变体、八度、升降号切换、试听）、和弦小游戏（看和弦、和弦图、耳训、看和弦弹、凭记忆弹、自定义）、30–240 BPM 节拍器、20,000+ 歌曲（FAQ）与 500K+ 曲库（About）等；含课程与视频教程 [38][40]。官网将订阅分为 Tools / Play / Unlimited 三档（2026-12-20 节日首年 $23.99 / $35.99 / $109.99，次年 $29.99 / $39.99 / $139.99）[39]。歌曲需联网、不可离线 [40]。

**对 Fretloom 的启示。** Chordify 证明"零门槛把歌变成可弹的和弦"是强需求，但它停在"和弦进行"；GuitarTuna 证明"免费单点工具"能带来巨大流量，但多档订阅与功能碎片化会稀释体验。Fretloom 的和弦词典应成为"能听、能看指板、能看指法、能放进进行"的学习工具，而不是静态图库；核心工具应保持免费/简单，避免 Tools/Play/Unlimited 式切割。

### 4.9 专项：耳力与指板训练

**Functional Ear Trainer**：基于 Alain Benbassat 的"功能耳训"法——先给调性背景（cadence），再让你辨认音在调内的级数/功能，而非孤立音程；强调每天 10 分钟、可自定义音集；Google Play 4.8 星、23.3K 评价、1M+ 下载、含内购 [41]。优点是单点极致、路径清晰；局限是只听不弹，与吉他指板没有连接。

**Fretboard Learn**：Google Play 上的 Fretboard Learn（Complete Think）提供 5 种模式（Identify / Locate / Locate All / Pace 闪卡 / Explore），最多 22 品，支持吉他/贝斯/班卓/尤克里里/曼陀林、3 套唱名、常用与自定义调弦、左右手与音符试听；4.3 星、790 评价、100K+ 下载，带广告 [42]。用户评价透露两个关键痛点：①"弹了 20 多年，终于开始记指板"——需求真实；②屏幕上保留品位数字会让人"按数字涂色"，无法迁移到真实吉他；还有人希望显示八度、增加音阶位置练习 [42]。

**Tenuto**：musictheory.net 的 iPhone/iPad 练习册，24 项练习 + 6 个计算器，涵盖音符/键盘/指板识别、音程/和弦/音阶听辨等；可针对弱项定制；Challenge Mode 可计时/限量；完全离线；可把进度报告发给老师 [43]。优点是离线、可配置、成熟；局限是 iOS 限定、通用乐理而非吉他路径。

**Fretonomy**：指板"全能训练箱"：音符、音程、和弦、音阶、五线谱、五度圈、耳训；1000+ 音阶；可用真实乐器演奏并由麦克风识别（Instrument Mode）；Automatic Mode 自动演示；9 种乐器；另有调音器、节拍器、和弦进行/六线谱生成器 [44]。优点是广度与可定制性惊人；局限是工具多、路径弱，容易变成"功能陈列"。

**对 Fretloom 的启示。** Functional Ear Trainer 的"调性内音级"比孤立音程更接近真实听音；Fretboard Learn 的"多模式 + 限定弦/品范围"值得复用；Tenuto 的"离线 + 弱项定制 + 报告"适合本地 PWA；Fretonomy 的"真琴模式"是 P2 方向。同类中的 Guitar Scales 类应用多聚焦于音阶指型图与伴奏，本次以 Fretonomy（含 1000+ 音阶）作为代表，不再单列。最重要的缺口是：这些工具都把"听"和"在指板上找"分开——**Fretloom 应把它们合成一个动作：听到一个音（或一个音级），在指板上点出它，再弹出来。**

### 4.10 补充观察：Pickup Music 与 SmartChords

**Pickup Music** 的定位直接命中"中级平台期"：官网 FAQ 描述很多玩家"卡在原地，反复弹同样的东西，刷免费视频但什么都没留下"；它用 6 个 grade 的学习路径（每天的小课 + play-along 练习 + workout），每级以"与真实乐队合奏一首歌"收尾，并配 1 对 1 视频反馈、每周直播课；Web/平板/手机进度同步；会员 $239/年，提供 60 天退款 [45]。启示：把"阶段目标 → 每日任务 → 完整作品"串起来，是解决平台期的有效结构；人工反馈 Fretloom 做不了，但"完整曲目录音 + 自评 + 周报"可以模拟其成就感。

**SmartChords** 把"和弦—指板/键盘—声音—MIDI"连成一条线，强调"同一组音，在手上、在扬声器里、在 MIDI 文件里"，并提供进行编辑与 MIDI 导出 [46]。启示：和弦词典不应只是查指法，而应让用户"点一下，听到、看到、弹到、带走"。

---

## 5. 功能矩阵

**图例：** ● 有且为核心/完整；◐ 部分具备/受限/非核心；○ 未见或未核实（不代表没有）；— 不适用。依据为抓取日的公开资料与评测；"实时反馈"指对演奏的音准/节奏做自动判断，不含调音器。

### 5.1 综合平台

| 能力 | Fender Play | Yousician | Guitar Pro 8 | Ultimate Guitar | JustinGuitar | TrueFire | Rocksmith+ |
|---|---|---|---|---|---|---|---|
| 课程路径 | ● | ● | ○ | ◐ | ● | ● | ◐ |
| 实时听音反馈 | ◐ | ● | ○ | ◐ | ○ | ○ | ● |
| 跟练播放器（循环/变速/伴奏） | ● | ● | ● | ● | ◐ | ● | ● |
| 曲库/内置练习 | ● | ● | ◐ | ● | ● | ● | ● |
| 指板可视化 | ◐ | ● | ◐ | ◐ | ◐ | ◐ | ● |
| 音阶库 | ◐ | ◐ | ● | ○ | ◐ | ◐ | ○ |
| 和弦库/图 | ◐ | ◐ | ● | ● | ● | ◐ | ◐ |
| 耳训 | ○ | ◐ | ○ | ○ | ◐ | ◐ | ○ |
| 节拍器 | ● | ○ | ● | ● | ● | ● | ○ |
| 进度/连续记录 | ● | ● | ○ | ◐ | ● | ● | ● |
| 离线 | ○ | ○ | ● | ◐ | ○ | ◐ | ○ |
| 社区 | ○ | ◐ | ◐ | ● | ● | ● | ◐ |
| 多端 | ● | ● | ◐ | ● | ● | ● | ● |

> 说明：Fender Play 的"实时反馈"为 Beta；UG 的听音 Practice Mode 仅 App 内、需 Pro/Pro+；Guitar Pro 的"曲库"指 mySongBook 另订，离线为本地软件；Rocksmith+ 离线为 ○（Steam 标注需永久联网）；TrueFire 的离线仅限单独买断的课程（All Access 为流媒体）；JustinGuitar 的耳训/节拍器部分以独立工具或课程形式提供。

### 5.2 工具与专项产品

| 能力 | Chordify | GuitarTuna | Functional Ear Trainer | Fretboard Learn | Tenuto | Fretonomy | Pickup Music |
|---|---|---|---|---|---|---|---|
| 课程路径 | ○ | ◐ | ◐ | ○ | ○ | ○ | ● |
| 指板可视化 | ◐ | ◐ | ○ | ● | ● | ● | ◐ |
| 音阶/和弦库 | ◐ | ● | ○ | ○ | ● | ● | ◐ |
| 耳训 | ○ | ◐ | ● | ◐ | ● | ● | ○ |
| 跟练播放器 | ● | ● | ○ | ○ | ○ | ◐ | ● |
| 实时反馈 | ○ | ○ | ○ | ○ | ○ | ◐ | ◐ |
| 节拍器 | ◐ | ● | ○ | ○ | ○ | ● | ◐ |
| 进度/连续记录 | ○ | ◐ | ◐ | ◐ | ● | ● | ● |
| 离线 | ○ | ○ | ◐ | ◐ | ● | ◐ | ◐ |
| 多端 | ● | ● | ◐ | ◐ | ○ | ◐ | ● |
| 免费入口 | ◐ | ● | ◐ | ● | ○ | ◐ | ◐ |

> 说明：Chordify 的节拍器仅在 Premium Plus；GuitarTuna 的"实时反馈"不计入免费调音器的音高检测；Pickup Music 的"实时反馈"指人工 1v1 视频点评（异步），不是自动听音；Fretonomy 的实时反馈来自 Instrument Mode 的真琴收音；Tenuto 仅 iPhone/iPad。

---

## 6. 用户痛点与机会缺口

**典型用户画像。** 25–40 岁成人，会按 C/G/Am/Em 等开放和弦与几个分解型，能照 TAB 弹《天空之城》一类简单指弹；但被问到"五弦三品是什么音""这句旋律还能在哪根弦上弹""换到 G 调怎么弹"时会卡住；练习方式是把整曲循环很多遍，错了也不知道错在哪。他们不是"零基础"，所以被初学者课程劝退；又没到"系统学乐理"的阶段，所以被 TrueFire 式大库淹没。

| # | 痛点 | 现有产品的表现与证据 | 机会缺口 |
|---|---|---|---|
| 1 | **指板"失语"**：会按形状，不会说音名/音程 | Fender Play 重应用轻指板理论 [6]；Yousician 把指板/耳训放进 5 级 Knowledge 主题，是 10 级中的旁支 [10]；Fretboard Learn 用户"弹了 20 年才终于开始记音" [42] | 以指板地图为主界面的"音名—位置—音程—音阶—和弦内音"训练，不依赖 TAB |
| 2 | **离开 TAB 就迷路，不会迁移** | 多数综合平台以 TAB/和弦谱为主；Fretboard Learn 评论"品位数字让人按数字涂色" [42]；UG 互动谱的指板视图仍是"照着弹" [18] | "无 TAB 模式"：隐藏品位数字、用音名/唱名/听觉提示；同一乐句换把位/换调重弹；"同音异弦"练习 |
| 3 | **中级平台期，不知道下一步练什么** | Pickup Music 把"intermediate plateau"作为核心定位 [45]；TrueFire 85,000 课、Fretonomy 1000+ 音阶带来选择瘫痪 [27][44]；Yousician "只适合初学者" [12]；JustinGuitar 进阶/风格有限 [25] | 诊断式入口 + 弱项引擎 + "今天 15 分钟练什么"；不按课程目录，而按能力短板组织 |
| 4 | **练习没有反馈，或反馈成本太高** | Fender Feedback Mode 仍是 Beta [5]；UG Practice Mode 仅 App 内且需 Pro+ [19]；Rocksmith+ 要线缆/麦克风/永久联网，曲库与口碑承压 [31][34]；Chordify 无演奏反馈 [37] | 轻反馈三件套：客观题即时判分（寻音/耳训/节奏）+ 录音回听 + 自评清单；可选单音麦克风校验（P2），不承诺复音识别 |
| 5 | **曲库很大，但"能弹的歌"没变多** | Yousician 热门歌多为简化版 [12]；UG 用户谱质量参差、官方谱要 Pro [18][20]；TrueFire 歌曲库约 400 首 [29]；Fender Play 歌曲多但深度浅 [5] | 精选 + 原创 + 一曲一概念；每首练习曲有明确 focus/goals/steps/tips 与"迁移作业"；少而可完成 |
| 6 | **订阅疲劳与价格不透明** | UG 网页 $99.99/年、App $39.99–$59.99、频繁促销与续费争议 [20]；GuitarTuna 三档订阅 [39]；Yousician 三档 [9]；TrueFire 促销价与常规价差距大 [26][29] | 本地优先、核心免费、价格透明、可导出数据；一次性解锁/买断可选项（需商业验证） |
| 7 | **"跨端"只解决了屏幕尺寸，没解决连续性** | Fender Play/Yousician 账号同步 [5][8]；Rocksmith+ 需永久联网 [31]；GuitarTuna 歌曲不可离线 [40]；Tenuto 完全离线但仅 iOS [43] | PWA 离线可用 + JSON 导出/导入 + 二维码迁移 + 分享卡片；后续再考虑可选云同步 |
| 8 | **指弹的"声部"需求没被满足** | Chordify/UG 和弦谱无旋律与内声部；Yousician 的 fingerpicking 只是技巧之一；TrueFire 有指弹课但淹没在大库中 [27]；Fender Play 以弹唱/拨片为主 | 围绕 Travis 交替低音、p/m/i/a 右手指法、旋律 + 低音 + 内声部、DADGAD/开放调弦、泛音/留白做结构化路径 |

**为什么是现在。** ① 竞品正集体走向"大而全 + 订阅 + AI 反馈"，留下了"轻量、专注、本地、成人化"的空位；② Web Audio、PWA 离线缓存与本地存储已经足以支撑音色合成、节拍器、指板交互与进度档案，不需要服务器即可做出高质量练习体验；③ 中文用户还面临英文界面、订阅支付、网络与曲目文化的门槛——中文界面、唱名/简谱切换、本地化曲目与微信分享，是国际产品短期不会补的空白；④ 指弹学习者在中文社区里长期依赖零散的 B 站教程与 TAB，缺少"结构化 + 可反馈"的工具。

---

## 7. 对 Fretloom 的产品设计建议

### 7.1 定位与价值主张

**一句话定位：** Fretloom 弦迹 = 面向"会弹一点、但指板不熟"的成人指弹玩家的"指板母语"训练器：用指板地图把音名、耳力、音阶/和弦内音与原创指弹短曲串成 10–15 分钟日课。

**三个支点：**

- **Map-first（指板是主界面，不是配图）：** 任何音阶、和弦、练习曲都能一键回到指板地图；用户始终知道"我在哪根弦、哪个品、哪个音"。
- **Ear-to-hand（先听/想，再找/弹）：** 耳训的答案不是选择题，而是在指板上找到位置并弹出来；寻音不只考记忆，也考"听到音 → 找到它"。
- **Practice-to-music（每个训练都落到音乐）：** 寻音之后立刻用一段短练习曲验证；练习曲再拆成"慢速分句 → 跟节拍 → 完整演奏 → 换调迁移"。

**不做什么：** 不做海量曲库、不做实时复音打分、不做儿童化闯关、不做多档订阅迷宫。

### 7.2 P0：上线前必须打磨的闭环

| 编号 | 举措 | 具体设计 | 验收指标（建议） |
|---|---|---|---|
| **P0-1** | **指板地图 2.0** | ① 着色层：音名 / 唱名 / 音程 / 音阶级数 / 和弦内音；② 点按发声；③ "同音异弦"高亮；④ 显示八度（如 C3/C4）；⑤ 左右手模式；⑥ 调弦：标准、Drop D、DADGAD；⑦ "隐藏音名/品位数字"练习模式；⑧ 一键从练习曲跳转到当前乐句的指板位置 | 30 秒内找到任意指定音；无提示模式正确率 ≥ 有提示模式的 80%；地图→练习曲跳转率 |
| **P0-2** | **寻音挑战自适应** | ① 题型：看位置选音名、听音找位置、给音名找位置（限定弦/品）、同音异弦、找某音全部位置、3 秒闪卡；② 自适应：按弦/品/音名记录错误与用时，下一轮约 70% 复习 + 30% 新题；③ 默认不限时，可选 Pace；④ 错题回放 + 正确答案在指板上高亮 | 7 日回访、正确率、平均用时、弱项弦/品错误率下降 |
| **P0-3** | **跟练播放器升级** | ① 连续速度 40–120%（5% 步进）；② A–B 循环与分句循环；③ 1–2 小节预备拍；④ 节拍器/重音；⑤ 当前音符、左右手指法高亮；⑥ 伴奏/单旋律轨切换；⑦ "无 TAB 模式"（只显示音名/唱名/指板点）；⑧ 一键练习脚本："慢速 3 遍 → 原速 1 遍" | 练习完成率、循环使用率、速度提升曲线、无 TAB 模式使用率 |
| **P0-4** | **诊断式入口** | 2–3 分钟体检：指板音名 8–10 题（跨弦/跨品/跨八度）+ 听音程/音级 4–5 题 + 10 秒节奏跟拍；输出"你已掌握 / 建议从第 2 阶段开始"；允许跳过任意 stage/item；"我会了"标记 | 新用户体检完成率、体检→首次练习转化、跳级用户 7 日留存 |
| **P0-5** | **学习档案 2.0** | ① 周报：练了多久、哪根弦/哪个品最弱、耳训正确率、完成曲目；② 指板热力图；③ "下一步"建议；④ 连续记录宽限（每月 2 次补签）；⑤ JSON 导出/导入；⑥ 可分享的周报卡片 | 周报打开率、7/30 日留存、导出成功率、连续记录恢复率 |
| **P0-6** | **耳力 × 指板** | ① 功能耳训：给调性背景 + 音级；② 音程/和弦性质；③ 答案用"在指板上点位置"或"弹出来"提交；④ 与练习曲的调/音阶联动（练 C 大调时只出 C 大调音级） | 耳训完成率、正确率、耳训正确率与寻音正确率的相关性 |
| **P0-7** | **和弦词典联动** | ① 多把位/转位指法图；② 实际发声音名；③ 和弦内音在指板地图上的位置；④ 与常用音阶的关系；⑤ 试听（分解/扫弦）；⑥ 常见进行（如 Em7–Cmaj7–G–D）；⑦ 变调夹/变调换算 | 词典→指板/练习曲跳转率；收藏与使用次数 |

> P0 的顺序建议：**P0-1 → P0-2 → P0-3 → P0-4 → P0-5**，P0-6/7 可与前几项并行。先保证"指板地图 + 寻音 + 跟练"三件套的体验密度，再补诊断与档案。

### 7.3 P1：增强留存与"完整作品"

- **弱项引擎与间隔复习：** 跨模块统一调度寻音、耳训、和弦与练习曲；"今日练习"自动生成 10/15/20 分钟套餐；弱项按"错误率 × 久未练习"排序。
- **录音回听与自评：** 用 MediaRecorder 录制练习；与节拍器对齐；"三档自评"（稳 / 有小错 / 需要再练）；每周一首完整曲目录音，形成"作品集"。
- **完整曲目与阶段作品：** 每阶段结束一首 60–90 秒完整指弹小曲（前奏/主歌/尾奏），提供"演奏模式"（无提示、只给节拍）。
- **调弦/变调夹/简谱：** DADGAD、Drop D、Open G；capo 计算；简谱/唱名切换（呼应 Guitar Pro 的 jiǎnpǔ 与中文用户习惯）。
- **内容扩展：** Travis 交替低音、p/m/i/a 分解、旋律 + 低音、击勾弦/滑音/泛音、12 小节布鲁斯、和弦旋律；每首练习曲带"迁移作业"（换调/换把位）。
- **PWA 体验：** 离线预缓存、安装引导、低端安卓性能、触控目标尺寸、横屏指板、键盘快捷键（桌面）。
- **轻社区：** 每周挑战（同一练习曲不同速度/调性）、分享卡片（成绩/热力图/曲目录音）、"练习搭子"可选；不做重论坛。
- **跨端连续性：** 导出/导入二维码；可选 WebDAV/云同步（用户自带存储）或账号同步。

### 7.4 P2：长期护城河或暂缓项

- **单音麦克风校验：** 寻音/耳训"弹出来"模式，先做单音音高检测（如 YIN/自相关），明确噪声与延迟边界；不做复音和弦识别。
- **真实听音反馈/跟练评分：** 只有在用户验证强需求后，评估合作或自研；不要为了对标 Yousician/Rocksmith 而仓促上线。
- **用户自有谱导入：** Guitar Pro / MusicXML / 文本 TAB 的本地解析，版权归用户；需解决格式兼容与指法映射。
- **教师/学生模式：** 周报分享、布置作业、查看班级弱项（Tenuto 报告思路）。
- **UGC 练习曲市场：** 审核、分级、版权机制（UG 的教训）。
- **AI 教练：** 基于本地数据生成练习计划与自然语言点评；先规则、后模型；避免"通用聊天机器人"式伪个性化。
- **原生壳/蓝牙踏板/MIDI 设备支持。**

### 7.5 避免照搬的 8 个坑

1. **曲库军备竞赛。** 版权贵、维护重、质量参差，且用户真正练会的歌并没有变多 [12][20][29]。Fretloom 的原创短曲库是优势，不要被"曲库数量"带偏。
2. **把实时听音反馈当 P0。** 它需要麦克风/线缆、延迟调优、标注数据与大量测试；Fender 的 Feedback Mode 仍是 Beta，Rocksmith+ 的口碑与联网要求是前车之鉴 [5][31][34]。
3. **功能分档与价格迷宫。** GuitarTuna 三档、Yousician 三档、UG 六类服务，都在增加"我到底买到了什么"的困惑 [9][19][39]。价格必须一眼看懂，续费规则必须提前说清。
4. **过度游戏化。** 星星、连击、宝箱可以带来短期留存，但成人用户会疲劳；Yousician 的视觉风格已被评测批评 [12]。用"能力证据"（热力图、弱项收敛、完整录音）替代"赌场式奖励"。
5. **大而全的目录。** TrueFire 85,000 课、Fretonomy 1000+ 音阶让人无从下手 [27][44]。首页只回答一个问题："今天练什么？"
6. **只练抽认卡、依赖品位数字。** Fretboard Learn 的用户已经指出"按数字涂色"无法迁移 [42]。寻音要逐步隐藏提示，并把音放到音阶/和弦/乐曲里。
7. **在线依赖与账号墙。** Rocksmith+ 永久联网、GuitarTuna 歌曲不可离线 [31][40]。Fretloom 的本地优先是差异化，别为了"云"丢掉它。
8. **版权侥幸。** 不要未经授权内置流行歌曲的 TAB/伴奏；用原创练习曲、公有领域素材或用户自有导入，把版权风险挡在门外。

### 7.6 待验证的假设（建议做 5–8 人访谈 + 可用性测试）

1. "指板失语"是否真是目标用户的第一痛点？还是"没时间/没计划/曲目太难"更靠前？
2. 用户更愿意从"寻音挑战"还是"跟练一首好听的短曲"进入？两者谁带来更高 7 日留存？
3. 没有麦克风时，"录音回听 + 自评"是否足以建立反馈感？用户会不会觉得"不够智能"？
4. 原创练习曲 vs. 用户熟悉的流行歌（授权翻弹/简化版），哪个更能驱动练习？
5. 跨端同步：手动导出/导入是否可接受？愿意为自动同步付多少钱？
6. 定价：免费核心 + 一次性解锁 vs. 订阅？目标用户对价格的敏感点在哪？
7. "无 TAB 模式"会不会让依赖 TAB 的用户受挫？如何渐进式撤掉拐杖（先隐藏品位数字，再隐藏整个 TAB）？
8. 成人用户对"打卡/连续记录"是激励还是压力？streak 宽限是否降低焦虑？

---

## 8. 参考文献

> 以下链接均于 2026-12-20（UTC+8）访问；价格、评分、评论数为当日页面快照。官网内容可能随版本与地区变化。

**Fender Play**

1. [Fender Play 官网首页](https://www.fender.com/play)
2. [Fender Play Subscription 商品页（价格与功能）](https://www.fender.com/products/fender-play-subscription)
3. [Fender Play Support：What is Practice Session?](https://play-support.fender.com/hc/en-us/articles/52721676934299-What-is-Practice-Session)
4. [Fender Play Support：How do I enable the microphone on my device for Feedback Mode?](https://play-support.fender.com/hc/en-us/articles/44539103448987-How-do-I-enable-the-microphone-on-my-device-for-Feedback-Mode)
5. [Guitar World：Fender Play review](https://www.guitarworld.com/reviews/fender-play-review)
6. [Guitar Chalk：Fender Play Review (2026)](https://www.guitarchalk.com/fender-play-review/)

**Yousician**

7. [Yousician 官网首页](https://yousician.com/)
8. [Yousician：Online Guitar Lessons](https://yousician.com/guitar)
9. [Yousician Support：Yousician Premium plans](https://support.yousician.com/hc/en-us/articles/115005189525-Yousician-Premium-plans)
10. [Yousician Support：How the guitar learning path works](https://support.yousician.com/hc/en-us/articles/206930639-How-the-guitar-learning-path-works)
11. [Yousician：Holiday Deal（价格页）](https://yousician.com/sale)
12. [Guitar World：Yousician review](https://www.guitarworld.com/reviews/yousician-review)

**Guitar Pro**

13. [Guitar Pro 官网首页](https://www.guitar-pro.com/)
14. [Guitar Pro 8：What's new](https://www.guitar-pro.com/c/10-guitar-pro-new-features)
15. [Guitar Pro：Products & Pricing](https://www.guitar-pro.com/10-products)

**Ultimate Guitar**

16. [Ultimate Guitar Pro](https://www.ultimate-guitar.com/pro/)
17. [Ultimate Guitar Support：What are "tab tools" and how to use them?](https://help.ultimate-guitar.com/en/articles/14880177-what-are-tab-tools-and-how-to-use-them)
18. [Ultimate Guitar Support：What is Ultimate Guitar Pro subscription?](https://help.ultimate-guitar.com/en/articles/6741560-what-is-ultimate-guitar-pro-subscription)
19. [Ultimate Guitar Support：Guide to Ultimate Guitar's premium services](https://help.ultimate-guitar.com/en/articles/6741293-guide-to-ultimate-guitar-s-premium-services)
20. [Guitar Chalk：Ultimate Guitar Pro Review (2026)](https://www.guitarchalk.com/ultimate-guitar-pro-review/)

**JustinGuitar**

21. [JustinGuitar 官网首页](https://www.justinguitar.com/)
22. [JustinGuitar：Using My Practice Assistant](https://www.justinguitar.com/guitar-lessons/using-my-practice-assistant-b1-117)
23. [JustinGuitar：Lessons & Songs App](https://www.justinguitar.com/store/lessons-songs-app)
24. [Justin Guitar App 官网](https://justinguitarapp.com/)
25. [Guitar Chalk：Our Full Justinguitar Review and Showcase](https://www.guitarchalk.com/justinguitar-review/)

**TrueFire**

26. [TrueFire：Pricing & Membership Plans](https://truefire.com/pricing)
27. [TrueFire 官网首页](https://truefire.com/)
28. [TrueFire Help：What do I get with a TrueFire All Access Plan?](https://intercom.help/truefire/en/articles/6702230-what-do-i-get-with-a-truefire-all-access-plan)
29. [Guitar World：TrueFire review](https://www.guitarworld.com/reviews/truefire-review)

**Rocksmith+**

30. [Rocksmith+ 官网（Ubisoft）](https://www.ubisoft.com/en-us/game/rocksmith/plus)
31. [Rocksmith+ on Steam](https://store.steampowered.com/app/2834910/Rocksmith/)
32. [Ubisoft Help：Getting started with Rocksmith+](https://www.ubisoft.com/en-us/help/rocksmith-plus/connectivity-and-performance/article/getting-started-with-rocksmith/000103861)
33. [Ubisoft Help：Connecting the Rocksmith Tuner app to Rocksmith+](https://www.ubisoft.com/en-gb/help/rocksmith-plus/connectivity-and-performance/article/connecting-the-rocksmith-tuner-app-to-rocksmith/000103842)
34. [Guitar World：Ubisoft Rocksmith+ review](https://www.guitarworld.com/reviews/ubisoft-rocksmith-review)
35. [Reddit r/rocksmith：Is there Session Mode in Rocksmith+?](https://www.reddit.com/r/rocksmith/comments/v77y7e/is_there_session_mode_in_rocksmith/)

**Chordify**

36. [Chordify Support：What are the subscription options?](https://support.chordify.net/hc/en-us/articles/360002273238-What-are-the-subscription-options)
37. [Guitar Chalk：Chordify Review (2026)](https://www.guitarchalk.com/chordify-review/)

**GuitarTuna**

38. [GuitarTuna：About](https://guitartuna.com/about)
39. [GuitarTuna：Plans & Pricing](https://guitartuna.com/pricing)
40. [Yousician Support：Frequently Asked Questions - GuitarTuna](https://support.yousician.com/hc/en-us/articles/48504694872209-Frequently-Asked-Questions-GuitarTuna)

**专项工具与补充**

41. [Functional Ear Trainer（Google Play）](https://play.google.com/store/apps/details?id=com.kaizen9.fet.android&hl=en-US)
42. [Fretboard Learn（Google Play）](https://play.google.com/store/apps/details?id=com.fretboard.game.android&hl=en-US)
43. [musictheory.net：Tenuto](https://www.musictheory.net/products/tenuto)
44. [Fretonomy：Fretboard Trainer](https://www.fretonomy.com/)
45. [Pickup Music 官网](https://www.pickupmusic.com/)
46. [SmartChords 官网](https://smartchords.com/en)
