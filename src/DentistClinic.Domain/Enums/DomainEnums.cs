namespace DentistClinic.Domain.Enums;

public enum ToothStatus
{
    Healthy = 0,
    Decay = 1,         // أحمر: تسوس أو حاجة لعلاج
    InProgress = 2,    // أصفر: قيد المعالجة
    Completed = 3,     // أخضر: مكتمل وسليم
    Extracted = 4,     // رمادي: مخلوع
    CrownOrImplant = 5 // أزرق: زراعة أو تاج زيركون
}

public enum AppointmentStatus
{
    Booked = 0,       // رمادي: محجوز
    Waiting = 1,      // برتقالي: قيد الانتظار
    WithDoctor = 2,   // أزرق: مع الطبيب
    Completed = 3,    // أخضر: مكتمل
    Cancelled = 4,    // أحمر: ملغى
    NoShow = 5        // لم يحضر
}

public enum UserRole
{
    Manager = 0,
    Doctor = 1,
    Secretary = 2
}

public enum CompensationType
{
    FlatPercentage = 0,
    PerProcedure = 1,
    SalaryOnly = 2,
    Hybrid = 3
}

public enum LicenseValidationStatus
{
    ValidActive = 0,
    ValidTrial = 1,
    TrialExpired = 2,
    TamperedClockDetected = 3,
    SignatureTampered = 4,
    HwidMismatch = 5,
    Expired = 6,
    InvalidFormat = 7,
    SeatLimitExceeded = 8
}

public enum InstallmentStatus
{
    Unpaid = 0,
    PartiallyPaid = 1,
    Paid = 2
}

public enum InstallmentAgingCategory
{
    CurrentActive = 0,    // منتظم
    OverdueUnder30 = 1,   // متأخر أقل من 30 يوماً
    CriticalOver60 = 2,   // دين متعثر أكثر من 60 يوماً
    Paid = 3
}

public enum DentalLabOrderStatus
{
    Sent = 0,
    InPreparation = 1,
    ReadyForDelivery = 2,
    DeliveredAndFitted = 3
}
