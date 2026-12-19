# نظام "عيادتي" لإدارة عيادات ومراكز طب الأسنان (Dental Clinic ERP)

حل برمجي متكامل مبني بلغة **C# (.NET 8)**، واجهات **WPF MVVM** و **WinForms**، وقواعد بيانات **Microsoft SQL Server** مع أداة التراخيص المستقلة **KeyGen (SQLite + RSA-2048)**.

---

## هيكلية المشاريع داخل `DentistClinicSolution.sln`

1. **`src/DentistClinic.Domain`**: الكيانات الأساسية (المرضى، الأطباء، مخطط الأسنان FDI، المواعيد، الأشعة، الأقساط، الأرشيف القديم، التدقيق الأمني).
2. **`src/DentistClinic.Application`**: منطق الأعمال النقي (محرك أتعاب الأطباء المرن للمانجر، توحيد الهواتف، أعمار الديون، روابط الواتساب، صلاحيات RBAC).
3. **`src/DentistClinic.Infrastructure`**: طبقة الوصول للبيانات (EF Core & Dapper)، التراخيص وبصمة العتاد (HWID + RSA-2048 + Anti-Clock Tampering)، تخزين الأشعة بالمسار فقط + المصغرات + الكاش، النسخ الاحتياطي 3-2-1 وتليجرام، الاكتشاف الشبكي UDP ومزامنة SignalR، واستيراد إكسل السريع بـ `SqlBulkCopy`.
4. **`src/DentistClinic.WpfUI`**: واجهات النظام الـ 6 باللغة العربية (RTL) ومخطط الأسنان التفاعلي المتجهي FDI وعارض الأشعة الطبي.
5. **`src/DentistClinic.KeyGen`**: أداة التراخيص المستقلة للمطورة (WinForms + RSA-2048 + SQLite) لتوليد مفاتيح التفعيل الفردية ومتعددة المقاعد.
6. **`src/DentistClinic.Updater`**: البرنامج المساعد للتحديثات عن بُعد (النسخ الاحتياطي الإجباري قبل التحديث واستبدال الملفات التنفيذية فقط).
7. **`Database/`**: سكربتات SQL Server لإنشاء قاعدة البيانات والهجرة التراكمية الآمنة (`01_CreateDatabase_Production.sql`, `02_Migrations_Sample_v1_to_v2.sql`).
8. **`tests/DentistClinic.Tests`**: اختبارات الوحدة (xUnit) لمنطق التشفير والأتعاب والترحيل والصلاحيات.

---

## خطوات التشغيل والبناء في Visual Studio 2022

1. **المتطلبات:**
   - تثبيت **.NET 8.0 SDK** مع حزمة **.NET Desktop Development** في Visual Studio 2022.
   - تثبيت **Microsoft SQL Server Express** (أو LocalDB).
2. **إنشاء قاعدة البيانات:**
   - افتح ملف `Database/01_CreateDatabase_Production.sql` في SQL Server Management Studio (SSMS) وقم بتنفيذه لإنشاء قاعدة البيانات `DentistClinicDB`.
3. **إعداد مفاتيح التشفير RSA-2048 (لمرة واحدة فقط):**
   - شغّل مشروع `DentistClinic.KeyGen` واضغط على **"توليد زوج مفاتيح RSA جديد"**.
   - انسخ محتوى ملف `DeveloperKeys/ClinicApp_PublicKey.xml` وضعه في الثابت `_publicKeyXml` داخل `src/DentistClinic.Infrastructure/Licensing/ClinicLicenseService.cs`.
   - احتفظ بملف `ClinicApp_PrivateKey.xml` وقاعدة `KeyGenArchive.db` في حاسوبكِ الشخصي ولا ترفقيهما مع نسخة العيادة.
4. **بناء المشروع وتشغيل الاختبارات:**
   - افتح `DentistClinicSolution.sln` في Visual Studio 2022.
   - اضغط `Build Solution` (`Ctrl+Shift+B`) لاستعادة حزم NuGet وبناء جميع المشاريع.
   - شغّل `Test Explorer` للتأكد من نجاح جميع اختبارات `DentistClinic.Tests`.
5. **تجهيز ملفات التشغيل للعيادة:**
   - ضع ملف `Updater.exe` الناتج عن مشروع `DentistClinic.Updater` في نفس مجلد `DentistClinic.exe`.
