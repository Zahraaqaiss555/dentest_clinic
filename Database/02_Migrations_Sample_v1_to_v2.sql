-- ============================================================================
-- مثال على الهجرة التراكمية الآمنة لقاعدة البيانات (Incremental Schema Migration)
-- الانتقال من الإصدار 1 إلى الإصدار 2 دون مساس ببيانات المرضى أو الفواتير
-- ============================================================================
USE DentistClinicDB;
GO

SET XACT_ABORT ON;
BEGIN TRANSACTION;

DECLARE @CurrentVersion INT = (SELECT ISNULL(MAX(VersionNumber), 0) FROM dbo.__DBVersion);

IF @CurrentVersion < 2
BEGIN
    -- القاعدة الذهبية: أي عمود جديد على جدول قديم يجب أن يقبل NULL أو يملك DEFAULT
    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Patients') AND name = N'BloodGroup')
    BEGIN
        ALTER TABLE dbo.Patients ADD BloodGroup NVARCHAR(10) NULL;
    END

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.ClinicSettings') AND name = N'CurrencySymbol')
    BEGIN
        ALTER TABLE dbo.ClinicSettings ADD CurrencySymbol NVARCHAR(20) NOT NULL DEFAULT N'د.ع';
    END

    INSERT INTO dbo.__DBVersion (VersionNumber, ReleaseNotes)
    VALUES (2, N'إضافة فصيلة الدم للمريض ورمز العملة الافتراضي');
END

COMMIT TRANSACTION;
GO
