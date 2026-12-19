using System.Linq.Expressions;
using DentistClinic.Domain.Entities;
using DentistClinic.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DentistClinic.Infrastructure.Data;

public sealed class ClinicDbContext : DbContext, IUnitOfWork
{
    public ClinicDbContext(DbContextOptions<ClinicDbContext> options) : base(options) { }

    public DbSet<DbVersionEntry> DbVersions => Set<DbVersionEntry>();
    public DbSet<AppUser> AppUsers => Set<AppUser>();
    public DbSet<Doctor> Doctors => Set<Doctor>();
    public DbSet<DoctorProcedureRate> DoctorProcedureRates => Set<DoctorProcedureRate>();
    public DbSet<DoctorPayout> DoctorPayouts => Set<DoctorPayout>();
    public DbSet<ClinicRoom> ClinicRooms => Set<ClinicRoom>();
    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<LegacyArchive> LegacyArchives => Set<LegacyArchive>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<ToothTreatment> ToothTreatments => Set<ToothTreatment>();
    public DbSet<ClinicalDraft> ClinicalDrafts => Set<ClinicalDraft>();
    public DbSet<PatientXray> PatientXrays => Set<PatientXray>();
    public DbSet<TreatmentPlan> TreatmentPlans => Set<TreatmentPlan>();
    public DbSet<InstallmentSchedule> InstallmentSchedules => Set<InstallmentSchedule>();
    public DbSet<BillingPayment> BillingPayments => Set<BillingPayment>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<DailyExpense> DailyExpenses => Set<DailyExpense>();
    public DbSet<DentalLab> DentalLabs => Set<DentalLab>();
    public DbSet<DentalLabOrder> DentalLabOrders => Set<DentalLabOrder>();
    public DbSet<InventoryItem> InventoryItems => Set<InventoryItem>();
    public DbSet<ConnectedWorkstation> ConnectedWorkstations => Set<ConnectedWorkstation>();
    public DbSet<ClinicSettings> ClinicSettings => Set<ClinicSettings>();
    public DbSet<SystemLicense> SystemLicenses => Set<SystemLicense>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<DbVersionEntry>(e =>
        {
            e.ToTable("__DBVersion");
            e.HasKey(x => x.VersionNumber);
        });

        modelBuilder.Entity<AppUser>(e =>
        {
            e.HasKey(x => x.UserId);
            e.Property(x => x.Role).HasConversion<string>().HasMaxLength(40);
            e.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<Doctor>(e =>
        {
            e.HasKey(x => x.DoctorId);
            e.Property(x => x.CompensationType).HasConversion<string>().HasMaxLength(50);
            e.Property(x => x.DefaultCommissionPercentage).HasPrecision(5, 2);
            e.Property(x => x.FixedSalary).HasPrecision(18, 2);
            e.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<DoctorProcedureRate>(e =>
        {
            e.HasKey(x => x.RateId);
            e.Property(x => x.CustomCommissionPercentage).HasPrecision(5, 2);
            e.HasOne(x => x.Doctor).WithMany(d => d.ProcedureRates).HasForeignKey(x => x.DoctorId);
        });

        modelBuilder.Entity<DoctorPayout>(e =>
        {
            e.HasKey(x => x.PayoutId);
            e.Property(x => x.AmountPaid).HasPrecision(18, 2);
            e.HasOne(x => x.Doctor).WithMany(d => d.Payouts).HasForeignKey(x => x.DoctorId);
        });

        modelBuilder.Entity<ClinicRoom>().HasKey(x => x.RoomId);

        modelBuilder.Entity<Patient>(e =>
        {
            e.HasKey(x => x.PatientId);
            e.HasIndex(x => x.FileNumber).IsUnique();
            e.Property(x => x.RowVersion).IsRowVersion();
            e.Ignore(x => x.HasCriticalMedicalAlert);
            e.Ignore(x => x.AgeYears);
            e.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<LegacyArchive>(e =>
        {
            e.HasKey(x => x.ArchiveId);
            e.HasOne(x => x.Patient).WithMany(p => p.LegacyArchives).HasForeignKey(x => x.PatientId);
        });

        modelBuilder.Entity<Appointment>(e =>
        {
            e.HasKey(x => x.AppointmentId);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<ToothTreatment>(e =>
        {
            e.HasKey(x => x.TreatmentId);
            e.Property(x => x.ToothStatus).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.Cost).HasPrecision(18, 2);
            e.Property(x => x.LabCostDeducted).HasPrecision(18, 2);
            e.Property(x => x.DoctorCommissionEarned).HasPrecision(18, 2);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<ClinicalDraft>().HasKey(x => x.DraftId);

        modelBuilder.Entity<PatientXray>(e =>
        {
            e.HasKey(x => x.XrayId);
            e.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<TreatmentPlan>(e =>
        {
            e.HasKey(x => x.PlanId);
            e.Property(x => x.TotalAmount).HasPrecision(18, 2);
            e.Property(x => x.PaidAmount).HasPrecision(18, 2);
            e.Ignore(x => x.RemainingAmount);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<InstallmentSchedule>(e =>
        {
            e.HasKey(x => x.InstallmentId);
            e.Property(x => x.AmountDue).HasPrecision(18, 2);
            e.Property(x => x.AmountPaid).HasPrecision(18, 2);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
            e.HasOne(x => x.Plan).WithMany(p => p.Installments).HasForeignKey(x => x.PlanId);
        });

        modelBuilder.Entity<BillingPayment>(e =>
        {
            e.HasKey(x => x.PaymentId);
            e.HasIndex(x => x.InvoiceNumber).IsUnique();
            e.Property(x => x.AmountPaid).HasPrecision(18, 2);
            e.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<AuditLog>().HasKey(x => x.LogId);

        modelBuilder.Entity<DailyExpense>(e =>
        {
            e.HasKey(x => x.ExpenseId);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<DentalLab>().HasKey(x => x.LabId);

        modelBuilder.Entity<DentalLabOrder>(e =>
        {
            e.HasKey(x => x.OrderId);
            e.Property(x => x.TotalCost).HasPrecision(18, 2);
            e.Property(x => x.PaidCost).HasPrecision(18, 2);
            e.Ignore(x => x.RemainingCost);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
            e.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<InventoryItem>(e =>
        {
            e.HasKey(x => x.ItemId);
            e.Ignore(x => x.StockAlertLevel);
        });

        modelBuilder.Entity<ConnectedWorkstation>().HasKey(x => x.WorkstationId);
        modelBuilder.Entity<ClinicSettings>().HasKey(x => x.Id);
        modelBuilder.Entity<SystemLicense>().ToTable("SystemLicense").HasKey(x => x.Id);
    }

    public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken ct = default)
    {
        await using var transaction = await Database.BeginTransactionAsync(ct);
        try
        {
            await work(ct);
            await SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }
}

public sealed class EfRepository<T> : IRepository<T> where T : class
{
    private readonly ClinicDbContext _context;
    public EfRepository(ClinicDbContext context) => _context = context;

    public async Task<T?> GetByIdAsync(int id, CancellationToken ct = default) =>
        await _context.Set<T>().FindAsync([id], ct);

    public async Task<IReadOnlyList<T>> ListAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken ct = default)
    {
        IQueryable<T> query = _context.Set<T>().AsNoTracking();
        if (predicate != null) query = query.Where(predicate);
        return await query.ToListAsync(ct);
    }

    public async Task AddAsync(T entity, CancellationToken ct = default) =>
        await _context.Set<T>().AddAsync(entity, ct);

    public void Update(T entity) => _context.Set<T>().Update(entity);
    public void Remove(T entity) => _context.Set<T>().Remove(entity);
}
