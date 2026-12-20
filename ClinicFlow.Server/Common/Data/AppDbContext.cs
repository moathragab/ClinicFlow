using ClinicFlow.Server.Modules.Appointments.Domain;
using ClinicFlow.Server.Modules.Directory.Domain;
using ClinicFlow.Server.Modules.Identity.Domain;
using ClinicFlow.Server.Modules.MedicalRecords.Domain;
using ClinicFlow.Server.Modules.Notifications.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClinicFlow.Server.Common.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Specialty> Specialties => Set<Specialty>();
    public DbSet<Doctor> Doctors => Set<Doctor>();
    public DbSet<DoctorSchedule> DoctorSchedules => Set<DoctorSchedule>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<MedicalRecord> MedicalRecords => Set<MedicalRecord>();
    public DbSet<Prescription> Prescriptions => Set<Prescription>();
    public DbSet<MedicalAttachment> MedicalAttachments => Set<MedicalAttachment>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.Email).HasMaxLength(200).IsRequired();
            e.Property(x => x.FullName).HasMaxLength(160).IsRequired();
            e.Property(x => x.Role).HasMaxLength(32).IsRequired();
        });

        modelBuilder.Entity<RefreshToken>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => x.UserId);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Specialty>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Slug).IsUnique();
            e.Property(x => x.Name).HasMaxLength(120).IsRequired();
            e.Property(x => x.NameAr).HasMaxLength(120).IsRequired();
            e.Property(x => x.Slug).HasMaxLength(80).IsRequired();
        });

        modelBuilder.Entity<Doctor>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.UserId).IsUnique();
            e.Property(x => x.FullName).HasMaxLength(160).IsRequired();
            e.Property(x => x.FullNameAr).HasMaxLength(160).IsRequired();
            e.Property(x => x.ConsultationFee).HasPrecision(10, 2);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Specialty).WithMany().HasForeignKey(x => x.SpecialtyId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<DoctorSchedule>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.DoctorId, x.DayOfWeek }).IsUnique();
            e.HasOne(x => x.Doctor).WithMany(d => d.Schedules).HasForeignKey(x => x.DoctorId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Appointment>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.CheckInToken).IsUnique();
            e.HasIndex(x => new { x.PatientId, x.StartAtUtc });
            e.HasIndex(x => new { x.DoctorId, x.StartAtUtc })
                .HasDatabaseName("IX_Appointments_DoctorId_StartAtUtc_All");
            e.HasIndex(x => x.StartAtUtc);
            // Database-level double-booking guard for active slots
            e.HasIndex(x => new { x.DoctorId, x.StartAtUtc })
                .IsUnique()
                .HasFilter("\"Status\" <> 'Cancelled'");
            e.Property(x => x.Code).HasMaxLength(24).IsRequired();
            e.Property(x => x.Status).HasMaxLength(32).IsRequired();
            e.Property(x => x.CheckInToken).HasMaxLength(80).IsRequired();
            e.HasOne(x => x.Patient).WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Doctor).WithMany().HasForeignKey(x => x.DoctorId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MedicalRecord>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.AppointmentId).IsUnique();
            e.HasIndex(x => x.PatientId);
            e.HasIndex(x => x.DoctorId);
            e.Property(x => x.TemperatureC).HasPrecision(4, 1);
            e.HasOne(x => x.Appointment).WithMany().HasForeignKey(x => x.AppointmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Patient).WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Doctor).WithMany().HasForeignKey(x => x.DoctorId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Prescription>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasOne(x => x.MedicalRecord).WithMany(r => r.Prescriptions).HasForeignKey(x => x.MedicalRecordId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<MedicalAttachment>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasOne(x => x.MedicalRecord).WithMany(r => r.Attachments).HasForeignKey(x => x.MedicalRecordId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Notification>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<OutboxMessage>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.OccurredAtUtc)
                .HasDatabaseName("IX_OutboxMessages_Pending_OccurredAtUtc")
                .HasFilter("\"ProcessedAtUtc\" IS NULL AND \"RetryCount\" < 5");
        });
    }
}
