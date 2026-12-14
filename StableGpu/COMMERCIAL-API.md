# 声线工坊 Windows GPU v1.3 接入说明

## 安装与体验

完整解压 ZIP，双击 Install.cmd 打开原生 .NET 安装界面，自动检测显卡并测速。点击安装后复制到当前用户的 LocalAppData/Programs/XVoice-v1.3，并创建桌面快捷方式；关闭安装界面，再从桌面打开程序。不需要管理员权限或安装 .NET。也可直接运行 VoiceChange.RvcGpu.exe。

首次打开自动检测当前显卡：仅允许 NVIDIA 独立显存 >= 4GB（DXGI 报告至少 4,000,000,000 字节，兼容标称 4GiB 显卡的系统预留差额）。模型加载、预热后连续运行三秒非静音合成测试。P95 单块推理时间 <=182ms 绿灯，<=260ms 黄灯，>260ms 红灯。红灯允许试听但提示实时处理能力不足；不满足硬件门槛、测速失败时不能启动。切换显卡必须重新测速。

测速为吞吐评级，不代表端到端延迟；实际还包含音频块、上下文和 520ms 播放预缓冲。三秒不是整个安装或首次启动耗时，不足以判断长时间温度降频。测试不使用麦克风，不扣额度。

免费 guanguanV1、kikiV1，每个 Windows 用户每日 UTC+8 零点刷新 900 秒。从麦克风启动开始累计使用时间，包括静音；模型加载不计费。每秒写入 DPAPI 加密文件 LocalAppData/XVoice/Commercial/usage.dat。停止和关闭结算尾段。单会话限制同一用户同时运行一个进程。用尽主动停止，其他音色显示付费提示。

## 后台接口（团队待实现）

配置 commercial.json 中 ApiBaseUrl 为 HTTPS 服务根路径，LicensePublicKeyPem 为 RSA 公钥 PEM。客户端绝不能内置签名私钥。未配置后台时付费按钮明确提示未接入，不会模拟成功。付款后用户点击“已支付 · 刷新授权”。

POST /v1/orders

请求 JSON：`{"deviceId":"SHA256设备标识","product":"xvoice-windows","plan":"pro","clientVersion":"1.3.0"}`

成功 HTTP 200：`{"orderId":"订单号","checkoutUrl":"https://支付页面"}`。客户端打开 HTTPS 浏览器支付页面。后台负责支付提供商接入、价格、订单防重、登录/绑定、回调验签、付款核验与授权发放，不得信任客户端“已付款”声明。

POST /v1/licenses/refresh

请求 JSON：`{"deviceId":"SHA256设备标识","product":"xvoice-windows","clientVersion":"1.3.0"}`

成功 HTTP 200：`{"payload":"标准Base64编码的原始UTF8 claims JSON","signature":"标准Base64的RSA签名"}`。

claims 示例：`{"deviceId":"请求中的设备标识","product":"xvoice-windows","plan":"pro","expiresAt":"2027-12-31T23:59:59Z"}`。

服务端对 payload **解码后的原始字节**使用 RSA-SHA256 / PKCS#1 v1.5 签名。客户端先验签，再核对 deviceId/product/plan/到期时间。有效授权解锁全部本地音色、导入音色及无限使用时长。到期自动退回免费限制。离线使用已缓存、未过期授权，不支持实时撤销；建议服务端发放短期授权并后续添加自动刷新策略。

错误使用非2xx状态码（例如401/403/429），客户端不解锁。设备标识来自 Windows MachineGuid 的 SHA256，后台应增加账号、订单凭证或设备配对保护，避免仅凭设备号查询敏感资料。

## 商用边界

本版是付费接入原型：DPAPI 防明文修改，但本地配额可被删除记录、重装系统/换用户、改时钟或修改程序绕过；本地模型也可被复制。正式销售前应由服务器记录每日免费用量、签发短期使用凭证并加强支付身份核验。本版未建立真实支付后台，不声称具备防破解或严格的跨设备计费能力。

免费音色列表目前为配置项，用于团队调整试听内容；正式产品应将权益配置也纳入服务器签名。Install.cmd 仅作为启动入口，安装和测速均由应用原生 .NET 界面执行；仍需完整解压 ZIP，尚非单文件自解压安装器。发布前可接入代码签名和 MSI/EXE 打包流程。
