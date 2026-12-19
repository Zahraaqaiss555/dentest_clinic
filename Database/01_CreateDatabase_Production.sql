-- ============================================================================
-- نظام "عيادتي" لإدارة عيادات ومراكز طب الأسنان - سكربت الإنتاج الشامل
-- SQL Server DDL | Multi-PC Concurrency | Soft-Delete | Audit | ETL | Security
-- ============================================================================

IF DB_ID(N'DentistClinicDB') IS NULL
BEGIN
    CREATE DATABASE DentistClinicDB;
END
GO

ALTER DATABASE DentistClinicDB SET PAGE_VERIFY CHECKSUM;
GO

USE DentistClinicDB;
GO

-- 1. جدول تتبع إصدارات قاعدة البيانات للهجرة التلقائية الآمنة
IF OBJECT_ID(N'dbo.__DBVersion', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.__DBVersion (
        VersionNumber INT PRIMARY KEY,
        AppliedDate DATETIME NOT NULL DEFAULT GETDATE(),
        ReleaseNotes NVARCHAR(300) NULL
    );
    INSERT INTO dbo.__DBVersion (VersionNumber, ReleaseNotes)
    VALUES (1, N'الإصدار الأساسي الأول - نظام عيادتي المتكامل');
END
GO

-- 2. جدول المستخدمين والصلاحيات (RBAC)
IF OBJECT_ID(N'dbo.AppUsers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AppUsers (
        UserId INT IDENTITY(1,1) PRIMARY KEY,
        Username NVARCHAR(80) UNIQUE NOT NULL,
        PasswordHash NVARCHAR(256) NOT NULL,
        FullName NVARCHAR(150) NOT NULL,
        Role NVARCHAR(40) NOT NULL, -- 'Manager', 'Doctor', 'Secretary'
        DoctorId INT NULL,
        IsActive BIT NOT NULL DEFAULT 1,
        IsDeleted BIT NOT NULL DEFAULT 0,
        CreatedDate DATETIME NOT NULL DEFAULT GETDATE()
    );
END
GO

-- 3. جدول الأطباء والكادر ونماذج أتعاب الطبيب المرنة بإدارة المانجر
IF OBJECT_ID(N'dbo.Doctors', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Doctors (
        DoctorId INT IDENTITY(1,1) PRIMARY KEY,
        FullName NVARCHAR(150) NOT NULL,
        Specialty NVARCHAR(100) NOT NULL,
        PhoneNumber NVARCHAR(20) NULL,
        CompensationType NVARCHAR(50) NOT NULL DEFAULT N'Flat_Percentage', -- 'Flat_Percentage', 'Per_Procedure', 'Salary_Only', 'Hybrid'
        DefaultCommissionPercentage DECIMAL(5,2) NOT NULL DEFAULT 0,
        FixedSalary DECIMAL(18,2) NOT NULL DEFAULT 0,
        DeductLabCostBeforeCommission BIT NOT NULL DEFAULT 1,
        IsActive BIT NOT NULL DEFAULT 1,
        IsDeleted BIT NOT NULL DEFAULT 0
    );

    CREATE TABLE dbo.DoctorProcedureRates (
        RateId INT IDENTITY(1,1) PRIMARY KEY,
        DoctorId INT NOT NULL FOREIGN KEY REFERENCES dbo.Doctors(DoctorId),
        ProcedureCategory NVARCHAR(100) NOT NULL,
        CustomCommissionPercentage DECIMAL(5,2) NOT NULL
    );

    CREATE TABLE dbo.DoctorPayouts (
        PayoutId INT IDENTITY(1,1) PRIMARY KEY,
        DoctorId INT NOT NULL FOREIGN KEY REFERENCES dbo.Doctors(DoctorId),
        AmountPaid DECIMAL(18,2) NOT NULL,
        PayoutDate DATETIME NOT NULL DEFAULT GETDATE(),
        PaymentMethod NVARCHAR(50) NOT NULL DEFAULT N'نقداً',
        ApprovedByUserId INT NOT NULL,
        Notes NVARCHAR(300) NULL
    );
END
GO

-- 4. جدول الغرف وكراسي العلاج
IF OBJECT_ID(N'dbo.ClinicRooms', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ClinicRooms (
        RoomId INT IDENTITY(1,1) PRIMARY KEY,
        RoomName NVARCHAR(100) NOT NULL,
        ChairNumber INT NOT NULL,
        IsActive BIT NOT NULL DEFAULT 1
    );
END
GO

-- 5. جدول المرضى والملف الطبي مع الحذف الناعم والـ Concurrency
IF OBJECT_ID(N'dbo.Patients', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Patients (
        PatientId INT IDENTITY(1,1) PRIMARY KEY,
        FileNumber NVARCHAR(20) UNIQUE NOT NULL,
        LegacyFileNumber NVARCHAR(50) NULL,
        FullName NVARCHAR(150) NOT NULL,
        PhoneNumber NVARCHAR(20) NOT NULL,
        WhatsAppNumber NVARCHAR(20) NULL,
        DateOfBirth DATE NULL,
        Gender NVARCHAR(10) NOT NULL,
        HasDiabetes BIT NOT NULL DEFAULT 0,
        HasHypertension BIT NOT NULL DEFAULT 0,
        HasBleedingDisorder BIT NOT NULL DEFAULT 0,
        AllergiesSummary NVARCHAR(300) NULL,
        MedicalAlertNotes NVARCHAR(500) NULL,
        CreatedDate DATETIME NOT NULL DEFAULT GETDATE(),
        IsMigratedFromLegacy BIT NOT NULL DEFAULT 0,
        IsDeleted BIT NOT NULL DEFAULT 0,
        DeletedAt DATETIME NULL,
        DeletedByUserId INT NULL,
        RowVersion ROWVERSION NOT NULL
    );

    CREATE INDEX IX_Patients_Search ON dbo.Patients (FullName, PhoneNumber, FileNumber) WHERE IsDeleted = 0;
END
GO

-- 6. جدول أرشيف النظام القديم (للقراءة فقط دون تلويث الجداول التشغيلية)
IF OBJECT_ID(N'dbo.LegacyArchives', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.LegacyArchives (
        ArchiveId INT IDENTITY(1,1) PRIMARY KEY,
        PatientId INT NOT NULL FOREIGN KEY REFERENCES dbo.Patients(PatientId) ON DELETE CASCADE,
        ArchiveTitle NVARCHAR(150) NOT NULL,
        LegacyDetailsJson NVARCHAR(MAX) NOT NULL,
        OriginalDate DATETIME NULL,
        ImportedDate DATETIME NOT NULL DEFAULT GETDATE()
    );
END
GO

-- 7. جدول المواعيد وقائمة الانتظار الحية وقفل الخانات المتزامن
IF OBJECT_ID(N'dbo.Appointments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Appointments (
        AppointmentId INT IDENTITY(1,1) PRIMARY KEY,
        PatientId INT NOT NULL FOREIGN KEY REFERENCES dbo.Patients(PatientId),
        DoctorId INT NOT NULL FOREIGN KEY REFERENCES dbo.Doctors(DoctorId),
        RoomId INT NULL FOREIGN KEY REFERENCES dbo.ClinicRooms(RoomId),
        AppointmentDateTime DATETIME NOT NULL,
        DurationMinutes INT NOT NULL DEFAULT 30,
        ProcedureType NVARCHAR(100) NULL,
        Status NVARCHAR(30) NOT NULL, -- 'محجوز', 'قيد الانتظار', 'مع الطبيب', 'مكتمل', 'ملغى', 'لم يحضر'
        QueueOrder INT NULL,
        Notes NVARCHAR(500) NULL,
        LockedByMachine NVARCHAR(100) NULL,
        LockExpiresAt DATETIME NULL,
        IsDeleted BIT NOT NULL DEFAULT 0,
        RowVersion ROWVERSION NOT NULL
    );

    CREATE INDEX IX_Appointments_DateStatus ON dbo.Appointments (AppointmentDateTime, Status) WHERE IsDeleted = 0;
END
GO

-- 8. جدول مخطط الأسنان التفاعلي (FDI Odontogram) وحساب أتعاب الطبيب
IF OBJECT_ID(N'dbo.ToothTreatments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ToothTreatments (
        TreatmentId INT IDENTITY(1,1) PRIMARY KEY,
        PatientId INT NOT NULL FOREIGN KEY REFERENCES dbo.Patients(PatientId),
        DoctorId INT NOT NULL FOREIGN KEY REFERENCES dbo.Doctors(DoctorId),
        ToothNumber INT NOT NULL, -- 11..48 للبالغين و 51..85 للأطفال
        SurfacesAffected NVARCHAR(20) NULL, -- MODBL
        Diagnosis NVARCHAR(150) NOT NULL,
        ProcedureDone NVARCHAR(200) NOT NULL,
        ProcedureCategory NVARCHAR(100) NULL,
        ToothStatus NVARCHAR(30) NOT NULL, -- 'Decay', 'InProgress', 'Completed', 'Extracted', 'Crown_Implant'
        Cost DECIMAL(18,2) NOT NULL DEFAULT 0,
        LabCostDeducted DECIMAL(18,2) NOT NULL DEFAULT 0,
        DoctorCommissionEarned DECIMAL(18,2) NOT NULL DEFAULT 0,
        IsManagerOverridden BIT NOT NULL DEFAULT 0,
        ManagerOverrideReason NVARCHAR(250) NULL,
        TreatmentDate DATETIME NOT NULL DEFAULT GETDATE(),
        NextSessionPlan NVARCHAR(300) NULL,
        IsDeleted BIT NOT NULL DEFAULT 0,
        RowVersion ROWVERSION NOT NULL
    );
END
GO

-- 9. جدول مسودات الجلسات الطبية الحية (للحماية من انقطاع الكهرباء المفاجئ)
IF OBJECT_ID(N'dbo.ClinicalDrafts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ClinicalDrafts (
        DraftId INT IDENTITY(1,1) PRIMARY KEY,
        PatientId INT NOT NULL,
        DoctorId INT NOT NULL,
        MachineName NVARCHAR(100) NOT NULL,
        DraftContent NVARCHAR(MAX) NOT NULL,
        LastAutoSaved DATETIME NOT NULL DEFAULT GETDATE(),
        IsRecovered BIT NOT NULL DEFAULT 0
    );
END
GO

-- 10. جدول أرشيف صور الأشعة (المسار فقط لمنع تضخم قاعدة البيانات)
IF OBJECT_ID(N'dbo.PatientXrays', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PatientXrays (
        XrayId INT IDENTITY(1,1) PRIMARY KEY,
        PatientId INT NOT NULL FOREIGN KEY REFERENCES dbo.Patients(PatientId),
        ToothNumber INT NULL,
        XrayType NVARCHAR(50) NOT NULL,
        RelativeFilePath NVARCHAR(500) NOT NULL,
        ThumbnailPath NVARCHAR(500) NOT NULL,
        FileExtension NVARCHAR(10) NOT NULL,
        FileSizeBytes BIGINT NOT NULL,
        CaptureDate DATETIME NOT NULL DEFAULT GETDATE(),
        DoctorNotes NVARCHAR(500) NULL,
        CreatedByUserId INT NOT NULL,
        MachineName NVARCHAR(100) NULL,
        IsDeleted BIT NOT NULL DEFAULT 0
    );
END
GO

-- 11. الخطط العلاجية، الأقساط الزمنية، والمدفوعات
IF OBJECT_ID(N'dbo.TreatmentPlans', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.TreatmentPlans (
        PlanId INT IDENTITY(1,1) PRIMARY KEY,
        PatientId INT NOT NULL FOREIGN KEY REFERENCES dbo.Patients(PatientId),
        Title NVARCHAR(150) NOT NULL,
        TotalAmount DECIMAL(18,2) NOT NULL,
        PaidAmount DECIMAL(18,2) NOT NULL DEFAULT 0,
        RemainingAmount AS (TotalAmount - PaidAmount),
        StartDate DATE NOT NULL DEFAULT CAST(GETDATE() AS DATE),
        Status NVARCHAR(30) NOT NULL DEFAULT N'نشطة',
        IsOpeningBalance BIT NOT NULL DEFAULT 0,
        IsDeleted BIT NOT NULL DEFAULT 0,
        RowVersion ROWVERSION NOT NULL
    );

    CREATE TABLE dbo.InstallmentSchedules (
        InstallmentId INT IDENTITY(1,1) PRIMARY KEY,
        PlanId INT NOT NULL FOREIGN KEY REFERENCES dbo.TreatmentPlans(PlanId),
        DueDate DATE NOT NULL,
        AmountDue DECIMAL(18,2) NOT NULL,
        AmountPaid DECIMAL(18,2) NOT NULL DEFAULT 0,
        Status NVARCHAR(30) NOT NULL DEFAULT N'غير مسدد',
        PaidDate DATE NULL
    );

    CREATE TABLE dbo.BillingPayments (
        PaymentId INT IDENTITY(1,1) PRIMARY KEY,
        PlanId INT NULL FOREIGN KEY REFERENCES dbo.TreatmentPlans(PlanId),
        PatientId INT NOT NULL FOREIGN KEY REFERENCES dbo.Patients(PatientId),
        InvoiceNumber NVARCHAR(50) UNIQUE NOT NULL,
        AmountPaid DECIMAL(18,2) NOT NULL,
        PaymentDate DATETIME NOT NULL DEFAULT GETDATE(),
        PaymentMethod NVARCHAR(50) NOT NULL DEFAULT N'نقداً',
        ReceivedByUserId INT NOT NULL,
        MachineName NVARCHAR(100) NULL,
        Notes NVARCHAR(250) NULL,
        IsDeleted BIT NOT NULL DEFAULT 0
    );
END
GO

-- 12. سجل التدقيق والمراقبة الأمنية (Audit Trail)
IF OBJECT_ID(N'dbo.AuditLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AuditLogs (
        LogId BIGINT IDENTITY(1,1) PRIMARY KEY,
        UserId INT NOT NULL,
        ActionType NVARCHAR(50) NOT NULL,
        TableName NVARCHAR(100) NOT NULL,
        RecordId INT NOT NULL,
        OldValuesJson NVARCHAR(MAX) NULL,
        NewValuesJson NVARCHAR(MAX) NULL,
        Timestamp DATETIME NOT NULL DEFAULT GETDATE(),
        MachineName NVARCHAR(100) NULL
    );
END
GO

-- 13. المصروفات اليومية، معامل الأسنان، والمخزن
IF OBJECT_ID(N'dbo.DailyExpenses', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DailyExpenses (
        ExpenseId INT IDENTITY(1,1) PRIMARY KEY,
        Category NVARCHAR(100) NOT NULL,
        Amount DECIMAL(18,2) NOT NULL,
        ExpenseDate DATE NOT NULL DEFAULT CAST(GETDATE() AS DATE),
        Notes NVARCHAR(250) NULL,
        LoggedByUserId INT NOT NULL,
        IsDeleted BIT NOT NULL DEFAULT 0
    );

    CREATE TABLE dbo.DentalLabs (
        LabId INT IDENTITY(1,1) PRIMARY KEY,
        LabName NVARCHAR(100) NOT NULL,
        PhoneNumber NVARCHAR(20) NULL,
        ContactPerson NVARCHAR(100) NULL
    );

    CREATE TABLE dbo.DentalLabOrders (
        OrderId INT IDENTITY(1,1) PRIMARY KEY,
        LabId INT NOT NULL FOREIGN KEY REFERENCES dbo.DentalLabs(LabId),
        PatientId INT NOT NULL FOREIGN KEY REFERENCES dbo.Patients(PatientId),
        WorkType NVARCHAR(150) NOT NULL,
        SentDate DATE NOT NULL,
        ExpectedDeliveryDate DATE NOT NULL,
        ActualDeliveryDate DATE NULL,
        TotalCost DECIMAL(18,2) NOT NULL,
        PaidCost DECIMAL(18,2) NOT NULL DEFAULT 0,
        Status NVARCHAR(30) NOT NULL,
        IsDeleted BIT NOT NULL DEFAULT 0
    );

    CREATE TABLE dbo.InventoryItems (
        ItemId INT IDENTITY(1,1) PRIMARY KEY,
        ItemName NVARCHAR(150) NOT NULL,
        Category NVARCHAR(100) NOT NULL,
        CurrentQuantity INT NOT NULL,
        MinimumAlertThreshold INT NOT NULL,
        UnitOfMeasure NVARCHAR(50) NOT NULL DEFAULT N'علبة',
        LastUpdated DATETIME NOT NULL DEFAULT GETDATE()
    );
END
GO

-- 14. الأجهزة المتصلة، إعدادات العيادة، والترخيص
IF OBJECT_ID(N'dbo.ConnectedWorkstations', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ConnectedWorkstations (
        WorkstationId INT IDENTITY(1,1) PRIMARY KEY,
        MachineName NVARCHAR(100) UNIQUE NOT NULL,
        IpAddress NVARCHAR(50) NOT NULL,
        RoleAssigned NVARCHAR(50) NOT NULL,
        LastPingTime DATETIME NOT NULL DEFAULT GETDATE(),
        IsActive BIT NOT NULL DEFAULT 1
    );

    CREATE TABLE dbo.ClinicSettings (
        Id INT PRIMARY KEY DEFAULT 1,
        ClinicName NVARCHAR(150) NOT NULL,
        ClinicPhone NVARCHAR(50) NULL,
        ClinicAddress NVARCHAR(200) NULL,
        LogoPath NVARCHAR(500) NULL,
        SharedMediaUncPath NVARCHAR(500) NOT NULL DEFAULT N'\\RECEPTION-PC\ClinicMedia\',
        LocalMediaBasePath NVARCHAR(500) NOT NULL DEFAULT N'D:\ClinicData\Media\',
        LocalBackupPath NVARCHAR(500) NOT NULL DEFAULT N'D:\ClinicData\Backups\',
        RetentionDays INT NOT NULL DEFAULT 15,
        AutoBackupOnClose BIT NOT NULL DEFAULT 1,
        TelegramBackupToken NVARCHAR(255) NULL,
        TelegramChatId NVARCHAR(100) NULL,
        UpdateManifestUrl NVARCHAR(500) NULL
    );

    CREATE TABLE dbo.SystemLicense (
        Id INT PRIMARY KEY DEFAULT 1,
        HardwareId NVARCHAR(255) NOT NULL,
        EncryptedLicenseKey NVARCHAR(MAX) NULL,
        LicenseType NVARCHAR(50) NOT NULL DEFAULT N'Trial_30_Days',
        MaxAllowedSeats INT NOT NULL DEFAULT 1,
        TrialStartDate DATETIME NOT NULL DEFAULT GETUTCDATE(),
        TrialExpirationDate DATETIME NOT NULL,
        LastRunTimestamp DATETIME NOT NULL DEFAULT GETUTCDATE(),
        IsTampered BIT NOT NULL DEFAULT 0,
        IsActivated BIT NOT NULL DEFAULT 0
    );
END
GO

-- بيانات أولية افتراضية للبدء الفوري
IF NOT EXISTS (SELECT 1 FROM dbo.ClinicSettings WHERE Id = 1)
BEGIN
    INSERT INTO dbo.ClinicSettings (Id, ClinicName, ClinicPhone, ClinicAddress)
    VALUES (1, N'عيادتي لطب الأسنان', N'07700000000', N'بغداد - المنصور');
END
GO
