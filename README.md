<p align="center">
  <img src="Assets/appicon.png" alt="شعار كشّاف" width="200" />
</p>

<p align="center" style="font-size: 2em; font-weight: bold; margin: 15px 0 0 0;">كشّاف — Kashaf</p>

<p align="center">
  أداة خفيفة وسريعة لويندوز 10 و11 للالتقاط الفوري للنصوص من الشاشة والتعرّف عليها ضوئياً (OCR) وترجمتها لحظياً في نافذة عائمة أنيقة. اضغط مطولاً على مفتاح الاختصار (الافتراضي: <strong>Shift</strong>)، اسحب المؤشر فوق الكلمة أو النص، ثم ارفع يدك لتظهر الترجمة فوراً — مبنية باستخدام <strong>C# (.NET)</strong> و<strong>WPF</strong> و<strong>Windows.Media.Ocr</strong>.
</p>

<p align="center">
  <strong>العربية</strong> | <a href="README.en.md">English</a>
</p>

> لا حاجة لنسخ النصوص يدوياً، أو التعديل على ملفات الألعاب والبرامج، أو تثبيت محركات OCR ثقيلة. يعتمد كشّاف على محرك التعرّف الضوئي المدمج في ويندوز ويعمل بسلاسة فوق التطبيقات والألعاب (بما فيها وضع **Borderless Fullscreen**).

---

## عرض فيديو

https://github.com/user-attachments/assets/ae303dc9-a917-46e4-abba-6a24e79d7baf

---

## التحميل

يمكنك تحميل أحدث نسخة محمولة لويندوز (`Kashaf-v*-win-x64.zip`) من صفحة [GitHub Releases (الأحدث)](https://github.com/MohammadAboulEla/Kashaf/releases/latest):

* فك ضغط الأرشيف في أي مجلد وشغّل `Kashaf.exe`.
* يتطلب **Windows 10 (19041+) / Windows 11 (x64)** ومكوّن [.NET 10 Desktop Runtime (LTS)](https://dotnet.microsoft.com/download/dotnet/10.0) (ويعمل أيضاً تلقائياً على **.NET 9 / 10 / 11** عبر `RollForward=Major`).
* يتحقق كشّاف تلقائياً من وجود تحديثات جديدة على GitHub Releases مع شارة داخل التطبيق وإشعار اختياري، ويدعم التحديث التلقائي بضغطة زر مع فحص بصمة **SHA-256**.

---

## المميزات الأساسية

### نظام البروفايلات والتبديل التلقائي (Profiles & Auto-Switch)
* **تبويب مستقل للبروفايلات (`Profiles`) + شريط سريع علوي:** أنشئ أو انسخ أو أعد تسمية أي بروفايل، أو استعد البروفايلات المدمجة عبر نافذة تأكيد حديثة، مع التبديل السريع من قائمة أيقونة النظام (System Tray).
* **4 بروفايلات مدمجة جاهزة مع الشحن:**
  * **Default:** الإعداد القياسي العام بأزرار الإغلاق والتحديث وإخفاء تلقائي بالمؤقت.
  * **Petit Planet:** مهيأ لحوارات اللعبة (إخفاء الأزرار، Smart Colors + Highlight Colors، تغطية المنطقة المحددة، وإغلاق بالمؤقت أو بإبعاد الماوس).
  * **Web Browsers:** مرتبط بـ `chrome.exe`، `brave.exe`، `msedge.exe`، `firefox.exe`، `opera.exe`، `vivaldi.exe` (يظهر أسفل النص المحدد لإبقاء الصفحة مقروءة).
  * **Reading & PDF:** مرتبط بـ `Acrobat.exe`، `SumatraPDF.exe`، `WINWORD.EXE`، `Obsidian.exe` (نافذة أعرض وإغلاق يدوي حتى لا تختفي أثناء القراءة).
* **ربط تلقائي بالألعاب والتطبيقات:** فعّل **Auto-Switch** واربط كل بروفايل باسم ملف اللعبة/التطبيق (أو التقطه خلال 3 ثوانٍ بزر **Pick App**)، مع حقل **Profile Instructions & Notes** لتوثيق طريقة الإغلاق والاستخدام.

### الالتقاط الذكي ونطاق التطبيقات
* **اختصارات مرنة (Hold-and-Drag):** يدعم مفاتيح مفردة (`Shift`، `F9`، إلخ) أو اختصارات متعددة المفاتيح (`Alt + Shift + R`، `Ctrl + Shift`) عبر خطاف لوحة مفاتيح منخفض المستوى (`WH_KEYBOARD_LL`).
* **التقاط فائق السرعة خارج مسار الواجهة:** قراءة الشاشة وتحويل الصورة مباشرة عبر `LockBits` إلى `SoftwareBitmap` دون كتابة ملفات مؤقتة، مع خيار **Show in screen recordings / screenshots** للظهور في تسجيلات الفيديو أو إخفائه عبر `WDA_EXCLUDEFROMCAPTURE`.
* **تغطية المنطقة المحددة (Cover Selected Area):** يمدّد البطاقة لتغطي المنطقة المحددة بدقة مع الإبقاء على الهوامش الداخلية والـ Header ثابتين ومطابقين لمعاينة التصميم.
* **مؤشر انتظار متحرك:** ثلاث نقاط متحركة متوسّطة أثناء الترجمة تتكيّف تلقائياً مع لون وحجم خط الترجمة.
* **نطاق التطبيقات وحماية اللعب:** تشغيل على **جميع التطبيقات** أو قائمة محددة، مع **Require visible mouse cursor** لمنع التفعيل العرضي عند إخفاء المؤشر داخل الألعاب، وزر **Restart as Admin** للألعاب المرتفعة الصلاحيات.

### نظام الألوان الذكي وتصميم الويدجت والواجهة
* **نظام الألوان الذكي (Smart Color System):** يستخرج تلقائياً لون الخلفية ولون النص من كل منطقة محددة، مع تعطيل حقول لون الخلفية ولون النص بصرياً في الإعدادات للتنبيه بأنها تدار تلقائياً.
* **الحفاظ على ألوان الكلمات المميّزة (Highlight Color Preservation):** يكتشف الكلمات الملوّنة داخل النص الملتقط ويمرّرها عبر وسوم `<span id="k...">` لتظهر بنفس ألوانها في الترجمة (يعمل بأفضل شكل مع **Bing** و**Microsoft** و**Local LLM**).
* **قوالب مظهر موحدة (Style Presets):** دمج قالب الويدجت ومربع التحديد معاً في قائمة واحدة تضم 6 قوالب مدمجة (**Midnight Card**، **Frosted Light**، **Gaming HUD**، **Emerald Accent**، **Minimal Pill**، **Petit Planet**) مع حفظ واستبدال وحذف القوالب المخصصة.
* **واجهة حديثة بلا إطار (Frameless Fluent UI):** شريط عنوان موحد لكل النوافذ، نافذة اختيار ألوان WPF حديثة (`Hex` / `RGB` / طيف HSV / ألوان سريعة)، خيار **UI Font** في الإعدادات لتغيير خط الواجهة، ورسم نصوص حاد لمقياسات الشاشة مثل `125%`.
* **خطوط ذكية مع Cache محلي وFallback:** خط `Rubik` افتراضي — يستخدم الخط المثبت في ويندوز أولاً إن وُجد، وإلا يحمله مرة واحدة فقط من Google Fonts إلى `%AppData%\Kashaf\fonts_v2\`، مع سلسلة fallback إلى `Tahoma` ثم `Segoe UI`.
* **أوضاع إغلاق مبسطة (`Dismiss Mode`):** اختيار واضح بين `After timer`، أو `When mouse moves away`، أو `Timer or mouse away`، أو `Manual only (Close / Esc)`.

### مزوّدو الترجمة والنماذج المحلية (Offline LLM)
* **مزوّدات مجانية بدون مفاتيح API:** دعم **Bing** (افتراضي)، و**Microsoft Translator** (الاحتياطي الافتراضي)، و**Google Translate**، مع معالجة النصوص الطويلة وكاش LRU سريع.
* **تشغيل مدمج لخادم `llama-server.exe`:** تشغيل وإيقاف خادم النماذج المحلية مباشرة من داخل الإعدادات مع ضبط المنفذ (`Port`)، طبقات المعالج الرسومي (`-ngl`)، طول السياق (`-c`)، وسائط CLI الإضافية (`Extra CLI Args`)، والتشغيل التلقائي عند بدء كشّاف.

---

## المتطلبات
* **Windows 10 (19041+)** أو **Windows 11**
* [.NET 10 Desktop Runtime (LTS)](https://dotnet.microsoft.com/download/dotnet/10.0) (أو `.NET 9` / `.NET 11` Desktop Runtime)
* تثبيت حزمة لغة **Windows OCR** للغة المصدر (مثل `en-US`)

---

## تشغيل الترجمة المحلية عبر llama.cpp (أمثلة عملية)

يمكنك تشغيل أي نموذج `GGUF` محلياً بدون إنترنت عبر [llama.cpp](https://github.com/ggml-org/llama.cpp) بطريقتين:

### الطريقة 1: من داخل إعدادات كشّاف (المستحسنة)
1. افتح **Settings → General → Languages & Translator**.
2. اختر **Local LLM (llama-server)** في `Translation Provider`.
3. في قسم **Local `llama.cpp` Server Runner**:
   * حدّد مسار `llama-server.exe` (مثلاً `C:\src\llama\b12387\bin\llama-server.exe`).
   * حدّد ملف النموذج `.gguf`.
   * اضبط `Port` على `8080`، و`GPU Layers (-ngl)` على `99`، و`Ctx Size (-c)` على `4096`.
   * اضغط **Start Server** (ويمكنك تفعيل **Auto-start** ليبدأ تلقائياً مع كشّاف).

### الطريقة 2: تشغيل يدوي عبر سطر الأوامر (CLI)

**مثال 1 — نموذج `gemma-4-E4B-it-Q4_K_M.gguf` (نموذج محادثة عام):**
```powershell
C:\src\llama\b12387\bin\llama-server.exe -m "E:\GGUFs\gemma-4-E4B-it\gemma-4-E4B-it-Q4_K_M.gguf" --host 127.0.0.1 --port 8080 -ngl 99 -c 4096
```

**مثال 2 — نموذج `plamo-3-translate-0.8b-Q4_K_M.gguf` (مختص بالترجمة — سريع جداً):**
يقرأ هذا النموذج لغة الهدف من `chat-template-kwargs` وليس من الـ System Prompt فقط، لذا أضف الوسيطة التالية (أو ضعها في حقل **Extra CLI Args** داخل كشّاف):
```powershell
C:\src\llama\b12387\bin\llama-server.exe -m "E:\GGUFs\plamo-3-translate-0.8b\plamo-3-translate-0.8b-Q4_K_M.gguf" --host 127.0.0.1 --port 8080 -ngl 99 -c 4096 --chat-template-kwargs "{\"target_lang\":\"ar\"}"
```

### اختبار النماذج وسرعة الاستجابة
يحتوي المستودع على سكربت اختبار جاهز يقيس سرعة الترجمة، الحفاظ على الأسطر المتعددة، والحفاظ على وسوم ألوان الكلمات (`<span id="k...">`):
```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File "scripts\test-llama-translation.ps1" -ModelFilter "plamo" -ExtraArgs '--chat-template-kwargs "{\"target_lang\":\"ar\"}"'
```

---

## طريقة الاستخدام
1. شغّل `Kashaf.exe` — تفتح نافذة الإعدادات مباشرة (مع خيار **Start minimized to tray** للبدء مصغراً في شريط المهام).
2. اختر البروفايل المناسب أو اترك **Auto-Switch** مفعّلاً للتبديل التلقائي حسب اللعبة/المتصفح.
3. اضغط مطولاً على **Shift** (أو اختصارك المخصّص)، اسحب المؤشر فوق النص المطلوب، ثم ارفع يدك.
4. اضغط **Esc** أثناء السحب لإلغاء التحديد، أو أغلِق نافذة الترجمة حسب وضع الإغلاق المختار في البروفايل (**✕** أو **Esc** أو إبعاد الماوس أو المؤقت).

> **ملاحظة حول الألعاب بملء الشاشة:** يعمل كشّاف فوق وضع **Borderless Fullscreen** و**Windows 11 Fullscreen Optimizations**. الألعاب التي تعمل بوضع **True Exclusive Fullscreen** تمنع النوافذ العائمة الخارجية؛ يُنصح بتبديلها إلى **Borderless Fullscreen** من إعدادات الفيديو داخل اللعبة.

---

## البناء من المصدر

```powershell
dotnet build Kashaf.csproj -c Release
```

الملف التنفيذي الناتج: `bin\Release\net9.0-windows10.0.19041.0\Kashaf.exe`

---

## التخصيص وملفات الإعدادات
* **ملف الإعدادات والبروفايلات:** `%AppData%\Kashaf\settings.json` (قابل للتصدير والاستيراد من **Backup & Restore**)
* **كاش خطوط Google Fonts:** `%AppData%\Kashaf\fonts_v2\`
* **سجل الأخطاء:** `%AppData%\Kashaf\log.txt`

---

## الأمان ومكافحة الغش والخصوصية
* **مكافحة الغش (Anti-Cheat):** يعتمد كشّاف على خطاف لوحة مفاتيح عام (`WH_KEYBOARD_LL`) ونوافذ علوية شفافة، وقد تتحسس بعض أنظمة مكافحة الغش الصارمة في الألعاب الأونلاين التنافسية من هذه الآليات. استخدمه بحذر أو خصّصه عبر **App Scope**.
* **الخصوصية:** عند استخدام المزوّدات السحابية (`Bing` / `Microsoft` / `Google`) تُرسل النصوص الملتقطة عبر HTTPS للترجمة فقط. للخصوصية الكاملة دون اتصال بالإنترنت، اختر مزوّد **Local LLM**.

---

## البنية التقنية

```mermaid
graph TD
    A[GlobalHookService WH_KEYBOARD_LL] --> P[Profiles & Auto-Switch]
    P --> B[App Scope & Cursor Visibility]
    B --> C[SelectionOverlayWindow]
    C --> D[ScreenCaptureService LockBits]
    D --> E[OcrService Windows.Media.Ocr]
    D --> S[SmartColorService & HighlightColorService]
    E --> F[TranslationService Manager & Fallback]
    F --> G[Bing / Microsoft / Google / Local LLM]
    L[LlamaServerService] -.-> G
    S --> H[TranslationPopupWindow & WidgetCard]
    F --> H
    U[UpdateService GitHub Releases] --> H
```

---

## الرخصة

Copyright (c) 2026 Mohammad Aboul Ela.  
مرخّص تحت رخصة [GNU General Public License v3.0 (GPL-3.0)](LICENSE).

---

ادعمنا عبر PayPal

[![Donate](https://img.shields.io/badge/Support-PayPal-blue.svg)](https://paypal.me/mohammadmoustafa1)
