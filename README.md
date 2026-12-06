<p align="center">
  <img src="Assets/appicon.png" alt="شعار كشّاف" width="200" />
</p>

<p align="center" style="font-size: 2em; font-weight: bold; margin: 15px 0 0 0;">كشّاف — Kashaf</p>

<p align="center">
  أداة خفيفة وسريعة لويندوز 10 و11 للالتقاط الفوري للنصوص من الشاشة والتعرّف عليها ضوئياً (OCR) وترجمتها لحظياً في نافذة عائمة أنيقة. اضغط مطولاً على مفتاح الاختصار (الافتراضي: <strong>Shift</strong>)، اسحب المؤشر فوق الكلمة أو النص، ثم ارفع يدك لتظهر الترجمة فوراً — مبنية باستخدام <strong>C# (.NET 9)</strong> و<strong>WPF</strong> و<strong>Windows.Media.Ocr</strong>.
</p>

> لا حاجة لنسخ النصوص يدوياً، أو التعديل على ملفات الألعاب والبرامج، أو تثبيت محركات OCR ثقيلة. يعتمد كشّاف على محرك التعرّف الضوئي المدمج في ويندوز ويعمل بسلاسة فوق التطبيقات والألعاب (بما فيها وضع **Borderless Fullscreen**).

---

## المميزات الأساسية

### 🎯 الالتقاط الذكي ونطاق التطبيقات
* **اختصارات مرنة (Hold-and-Drag):** يدعم مفاتيح مفردة (`Shift`، `F9`، إلخ) أو اختصارات متعددة المفاتيح (`Alt + Shift + R`، `Ctrl + Shift`) عبر خطاف لوحة مفاتيح منخفض المستوى (`WH_KEYBOARD_LL`).
* **التقاط فائق السرعة خارج مسار الواجهة:** قراءة الشاشة وتحويل الصورة مباشرة عبر `LockBits` إلى `SoftwareBitmap` دون كتابة ملفات مؤقتة، مع عزل نوافذ كشّاف عن الالتقاط (`WDA_EXCLUDEFROMCAPTURE`) حتى لا تلتقط النافذة نفسها.
* **نطاق مخصص للتطبيقات (App Scope):** تشغيل كشّاف على **جميع التطبيقات**، أو **التطبيقات المدرجة فقط**، أو **الكل ما عدا المدرجة**، مع فحص كلٍّ من النافذة النشطة والنافذة الواقعة تحت المؤشر وزر **Pick (3s)** لالتقاط اسم أي لعبة أو برنامج بسهولة.
* **حماية من التفعيل العرضي أثناء اللعب:** خيار **Require visible mouse cursor** يمنع تفعيل الالتقاط عند إخفاء المؤشر داخل الألعاب (مثل استخدام `Shift` للجري)، مع إمكانية تعطيله للألعاب التي ترسم مؤشراً برمجياً خاصاً.
* **دعم الألعاب المرتفعة الصلاحيات:** زر **Restart as Admin** للتعامل مع الألعاب التي تعمل كمسؤول.

### 🎨 نظام تصميم مخصص للويدجت وتجربة استخدام مرنة
* **6 قوالب جاهزة + محرر تصميم كامل:** قوالب مدمجة (**Midnight Card**، **Frosted Light**، **Gaming HUD**، **Emerald Accent**، **Minimal Pill**، **Warm Paper**) مع إمكانية تعديل استدارة الزوايا (`Corner Radius`)، سُمك الإطار، أقصى عرض، الهوامش الداخلية، ألوان الخلفية والنصوص والأزرار، شفافية الخلفية، الشريط الجانبي (`Accent Bar`)، وضبابية الظل وشفافيته مع معاينة حيّة.
* **دعم خطوط النظام وGoogle Fonts:** تحميل وتخزين خطوط عربية وإنجليزية مختارة (`Cairo`، `Tajawal`، `Noto Sans Arabic`، `IBM Plex Sans Arabic`، `Almarai`، `Readex Pro`، `Amiri`، `Inter`، `Roboto`، `Poppins`) محلياً.
* **إغلاق ذكي عند ابتعاد الماوس:** خيار إخفاء نافذة الترجمة تلقائياً بمجرد ابتعاد المؤشر عنها بمسافة تحددها، إلى جانب المؤقت الزمني القابل للضبط وزر الإغلاق `✕` ومفتاح `Esc`.
* **إعادة الترجمة والنسخ التلقائي:** زر تحديث لإعادة الترجمة، وخيار نسخ الترجمة تلقائياً للحافظة، وتذكّر موضع وحجم نافذة الإعدادات.

### 🌐 مزوّدو الترجمة والنماذج المحلية (Offline LLM)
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
3. اضغط **Esc** أثناء السحب لإلغاء التحديد، أو أغلِق نافذة الترجمة عبر **✕** أو **Esc** أو بتحريك الماوس بعيداً عنها.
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
* **ملف الإعدادات:** `%AppData%\Kashaf\settings.json`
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
    "ShadowBlur": 16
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
    E --> F[TranslationService Manager & Fallback]
    F --> G[Bing / Microsoft / Google / Local LLM]
    F --> H[TranslationPopupWindow & WidgetCard]
```

---

## الرخصة

Copyright (c) 2026 Mohammad AboulEla.  
مرخّص تحت رخصة [GNU General Public License v3.0 (GPL-3.0)](LICENSE).

---

ادعمنا عبر PayPal

[![Donate](https://img.shields.io/badge/Support-PayPal-blue.svg)](https://paypal.me/mohammadmoustafa1)
