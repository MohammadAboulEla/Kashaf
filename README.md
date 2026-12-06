<p align="center">
  <img src="Assets/appicon.png" alt="شعار كشّاف" width="200" />
</p>

<p align="center" style="font-size: 2em; font-weight: bold; margin: 15px 0 0 0;">كشّاف — Kashaf</p>

<p align="center">
  أداة خفيفة وسريعة لويندوز 10 و11 للالتقاط الفوري للنصوص من الشاشة والتعرّف عليها ضوئياً (OCR) وترجمتها لحظياً في نافذة عائمة أنيقة. اضغط مطولاً على مفتاح الاختصار (الافتراضي: <strong>Shift</strong>)، اسحب المؤشر فوق الكلمة أو النص، ثم ارفع يدك لتظهر الترجمة فوراً — مبنية باستخدام <strong>C# (.NET 9)</strong> و<strong>WPF</strong> و<strong>Windows.Media.Ocr</strong>.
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
* يتطلب **Windows 10 (19041+) / Windows 11 (x64)** ومكوّن [.NET 9 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/9.0).
* يتحقق كشّاف تلقائياً من وجود تحديثات جديدة على GitHub Releases مع شارة داخل التطبيق وإشعار اختياري، ويدعم التحديث التلقائي بضغطة زر مع فحص بصمة **SHA-256**.

---

## المميزات الأساسية

### الالتقاط الذكي ونطاق التطبيقات
* **اختصارات مرنة (Hold-and-Drag):** يدعم مفاتيح مفردة (`Shift`، `F9`، إلخ) أو اختصارات متعددة المفاتيح (`Alt + Shift + R`، `Ctrl + Shift`) عبر خطاف لوحة مفاتيح منخفض المستوى (`WH_KEYBOARD_LL`).
* **التقاط فائق السرعة خارج مسار الواجهة:** قراءة الشاشة وتحويل الصورة مباشرة عبر `LockBits` إلى `SoftwareBitmap` دون كتابة ملفات مؤقتة، مع خيار **Show in screen recordings / screenshots** للظهور في تسجيلات الفيديو ولقطات الشاشة (أو إخفائه عبر `WDA_EXCLUDEFROMCAPTURE`).
* **تغطية المنطقة المحددة (Cover Selected Area):** خيار لتمديد الويدجت ليغطي كامل المنطقة المحددة بدقة (أثناء التحميل وبعد ظهور الترجمة) لإخفاء النص الأصلي أسفلها مع توسيط النص المترجم.
* **نطاق مخصص للتطبيقات (App Scope):** تشغيل كشّاف على **جميع التطبيقات**، أو **التطبيقات المدرجة فقط**، أو **الكل ما عدا المدرجة**، مع فحص كلٍّ من النافذة النشطة والنافذة الواقعة تحت المؤشر وزر **Pick (3s)** لالتقاط اسم أي لعبة أو برنامج بسهولة.
* **حماية من التفعيل العرضي أثناء اللعب:** خيار **Require visible mouse cursor** يمنع تفعيل الالتقاط عند إخفاء المؤشر داخل الألعاب (مثل استخدام `Shift` للجري)، مع إمكانية تعطيله للألعاب التي ترسم مؤشراً برمجياً خاصاً، وزر **Restart as Admin** للألعاب المرتفعة الصلاحيات.

### نظام الألوان الذكي وتصميم الويدجت ومستطيل التحديد
* **نظام الألوان الذكي (Smart Color System):** يستخرج تلقائياً لون الخلفية ولون النص من كل منطقة محددة ويطبّقهما على خلفية الويدجت ونص الترجمة مع الحفاظ على التباين والوضوح، ليتكيّف شكل الترجمة تلقائياً مع كل شاشة أو حوار داخل اللعبة.
* **قوالب جاهزة ومحفوظة للويدجت ومستطيل التحديد:** 6 قوالب مدمجة للويدجت (**Midnight Card**، **Frosted Light**، **Gaming HUD**، **Emerald Accent**، **Minimal Pill**، **Warm Paper**) و6 قوالب لمستطيل التحديد (**Ocean Blue**، **Neon Cyan**، **Emerald Focus**، **Amber Gold**، **Crimson Frame**، **Minimal Dashed**)، مع تحويل تلقائي إلى `Custom` عند التعديل وإمكانية حفظ القوالب المخصصة أو استبدالها بالاسم أو حذفها.
* **تخصيص شامل للشكل والخطوط:** تعديل استدارة الزوايا حتى `64 px`، سُمك الإطار، أقصى عرض، الهوامش الداخلية، تباعد الأسطر (`1.00x`–`2.20x`)، شفافية الخلفية، الشريط الجانبي (`Accent Bar`)، ضبابية الظل وشفافيته، وإخفاء أزرار الإغلاق والتحديث مع توسيط النص وتثبيت علامات الترقيم في اللغة العربية (RTL).
* **دعم خطوط النظام وGoogle Fonts:** تحميل وتخزين خطوط عربية وإنجليزية مختارة (`Cairo`، `Tajawal`، `Noto Sans Arabic`، `IBM Plex Sans Arabic`، `Almarai`، `Readex Pro`، `Amiri`، `Inter`، `Roboto`، `Poppins`) محلياً.
* **تجربة استخدام مرنة:** إخفاء تلقائي عند ابتعاد الماوس أو بعد مدة محددة أو عبر `Esc`، إعادة الترجمة، النسخ التلقائي للحافظة، مجموعات إعدادات قابلة للطي مع تذكّر الحالة، وتصدير/استيراد الإعدادات (`Export` / `Import`).

### مزوّدو الترجمة والنماذج المحلية (Offline LLM)
* **مزوّدات مجانية بدون مفاتيح API:** دعم **Bing** (افتراضي) و**Microsoft Translator** و**Google Translate**، مع معالجة النصوص الطويلة وحفظ كاش LRU سريع.
* **مزوّد احتياطي تلقائي (Fallback):** عند فشل المزوّد الأساسي أو انقطاعه، ينتقل كشّاف تلقائياً إلى المزوّد الاحتياطي الذي تختاره.
* **دعم النماذج المحلية (`llama-server` / OpenAI-Compatible):** ترجمة محلية كاملة دون إنترنت عبر `http://127.0.0.1:8080/v1` أو أي خادم متوافق مع OpenAI Chat Completions مع تخصيص `Model` و`Temperature` و`System Prompt`.

---

## المتطلبات
* **Windows 10 (19041+)** أو **Windows 11**
* [.NET 9 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/9.0) للتشغيل (أو .NET 9 SDK للبناء من المصدر)
* تثبيت حزمة لغة **Windows OCR** للغة المصدر (مثل `en-US`)

---

## طريقة الاستخدام
1. شغّل `Kashaf.exe` — تفتح نافذة الإعدادات مباشرة (مع خيار **Start minimized to tray** للبدء مصغراً في شريط المهام).
2. اضغط مطولاً على **Shift** (أو اختصارك المخصّص)، اسحب المؤشر فوق النص المطلوب، ثم ارفع يدك.
3. اضغط **Esc** أثناء السحب لإلغاء التحديد، أو أغلِق نافذة الترجمة عبر **✕** أو **Esc** أو بتحريك الماوس بعيداً عنها أو تلقائياً حسب المؤقت.
4. للوصول للإعدادات لاحقاً: انقر نقراً مزدوجاً أو بزر الفأرة الأيمن على أيقونة كشّاف في شريط المهام (Tray).

> **ملاحظة حول الألعاب بملء الشاشة:** يعمل كشّاف فوق وضع **Borderless Fullscreen** و**Windows 11 Fullscreen Optimizations**. الألعاب التي تعمل بوضع **True Exclusive Fullscreen** تمنع النوافذ العائمة الخارجية؛ يُنصح بتبديلها إلى **Borderless Fullscreen** من إعدادات الفيديو داخل اللعبة.

---

## البناء من المصدر

```powershell
dotnet build Kashaf.csproj -c Release
```

الملف التنفيذي الناتج: `bin\Release\net9.0-windows10.0.19041.0\Kashaf.exe`

---

## التخصيص وملفات الإعدادات
* **ملف الإعدادات:** `%AppData%\Kashaf\settings.json` (يمكنك أيضاً تصديره واستيراده من قسم **Backup & Restore** داخل الإعدادات)
* **كاش خطوط Google Fonts:** `%AppData%\Kashaf\fonts_v2\`
* **سجل الأخطاء:** `%AppData%\Kashaf\log.txt`
* **قوالب ويدجت مخصصة (اختياري):** أنشئ `%AppData%\Kashaf\themes.json` لإضافة قوالب جديدة أو تعديل القوالب المدمجة:

```json
[
  {
    "Id": "crimson-hud",
    "Name": "Crimson HUD",
    "Background": "#EB180D12",
    "BorderBrush": "#CCEF4444",
    "BorderThickness": 1.5,
    "CornerRadius": 6,
    "SourceForeground": "#FFFCA5A5",
    "TranslationForeground": "#FFFFFFFF",
    "ButtonForeground": "#FFFFFFFF",
    "ButtonBackground": "#22EF4444",
    "AccentBarBrush": "#FFEF4444",
    "Padding": "14,10",
    "ShadowOpacity": 0.45,
    "ShadowBlur": 16,
    "ShowActionButtons": true
  }
]
```

---

## الأمان ومكافحة الغش والخصوصية
* **مكافحة الغش (Anti-Cheat):** يعتمد كشّاف على خطاف لوحة مفاتيح عام (`WH_KEYBOARD_LL`) ونوافذ علوية شفافة، وقد تتحسس بعض أنظمة مكافحة الغش الصارمة في الألعاب الأونلاين التنافسية من هذه الآليات. استخدمه بحذر أو خصّصه عبر **App Scope**.
* **الخصوصية:** عند استخدام المزوّدات السحابية (`Bing` / `Microsoft` / `Google`) تُرسل النصوص الملتقطة عبر HTTPS للترجمة فقط. للخصوصية الكاملة دون اتصال بالإنترنت، اختر مزوّد **Local LLM**.

---

## البنية التقنية

```mermaid
graph TD
    A[GlobalHookService WH_KEYBOARD_LL] --> B[App Scope & Cursor Visibility]
    B --> C[SelectionOverlayWindow]
    C --> D[ScreenCaptureService LockBits]
    D --> E[OcrService Windows.Media.Ocr]
    D --> S[SmartColorService]
    E --> F[TranslationService Manager & Fallback]
    F --> G[Bing / Microsoft / Google / Local LLM]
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
