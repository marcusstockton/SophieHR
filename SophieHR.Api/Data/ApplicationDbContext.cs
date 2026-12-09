using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SophieHR.Api.Models;

namespace SophieHR.Api.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
        {
        }

        //protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        //{
        //    if (!optionsBuilder.IsConfigured)
        //    {
        //        IConfigurationRoot configuration = new ConfigurationBuilder()
        //            .SetBasePath(Directory.GetCurrentDirectory())
        //            .AddJsonFile("appsettings.json")
        //            .Build();
        //        var connectionString = configuration.GetConnectionString("DefaultConnection");
        //        //optionsBuilder.UseSqlServer(connectionString);
        //        optionsBuilder.UseNpgsql(connectionString);
        //    }
        //}

        public DbSet<Company> Companies { get; set; }
        public DbSet<CompanyConfig> CompanyConfigs { get; set; }
        public DbSet<CompanyAddress> CompanyAddresses { get; set; }
        public DbSet<EmployeeAddress> EmployeeAddresses { get; set; }
        public DbSet<Department> Departments { get; set; }
        public DbSet<Employee> Employees { get; set; }
        public DbSet<EmployeeAvatar> EmployeeAvatars { get; set; }
        public DbSet<Note> Notes { get; set; }
        public DbSet<LeaveRequest> LeaveRequests { get; set; }
        public DbSet<RefreshToken> RefreshTokens { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            builder.Entity<RefreshToken>(b =>
            {
                b.Property(x => x.TokenHash).IsRequired().HasMaxLength(64);
                b.Property(x => x.ReplacedByTokenHash).HasMaxLength(64);
                b.Property(x => x.ConcurrencyStamp).IsConcurrencyToken();
                b.HasIndex(x => x.TokenHash).IsUnique();
                b.HasIndex(x => new { x.UserId, x.FamilyId });
                b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<CompanyConfig>(b =>
            {
                b.HasOne(x => x.Company).WithOne(x => x.CompanyConfig).HasForeignKey<CompanyConfig>(x => x.CompanyId);
            });

            builder.Entity<Company>(b =>
            {
                b.Property(x => x.Name).IsRequired().HasMaxLength(200);
                //b.HasMany(x => x.Employees).WithOne(x => x.Company).HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Cascade);
                b.HasIndex(nameof(Company.Id), nameof(Company.Name)).IsUnique();
            });

            builder.Entity<ApplicationUser>(b =>
            {
                b.Property(x => x.FirstName).HasMaxLength(50);
                b.Property(x => x.LastName).HasMaxLength(50);
                b.HasIndex(nameof(ApplicationUser.Id), nameof(ApplicationUser.Email), nameof(ApplicationUser.UserName));
            });

            builder.Entity<LeaveRequest>(b =>
            {
                b.HasIndex(x => x.EmployeeId);
                b.Property(x => x.EmployeeId).IsRequired();
                b.Property(x => x.Comments).HasMaxLength(250);
                b.Property(x => x.LeaveType).HasConversion<int>().IsRequired();

                b.HasIndex(nameof(LeaveRequest.Id), nameof(LeaveRequest.EmployeeId));
            });

            builder.Entity<Address>(b =>
            {
                b.Property(x => x.Line1).IsRequired().HasMaxLength(50);
                b.Property(x => x.Line2).HasMaxLength(50);
                b.Property(x => x.Line3).HasMaxLength(50);
                b.Property(x => x.Line4).HasMaxLength(50);
                b.Property(x => x.County).HasMaxLength(50);
                b.Property(x => x.Postcode).IsRequired().HasMaxLength(8);

                b.HasIndex(nameof(Address.Id), nameof(Address.Postcode));
            });

            builder.Entity<Department>(b =>
            {
                b.Property(x => x.CompanyId).IsRequired();
                b.Property(x => x.Name).IsRequired().HasMaxLength(100);
                b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Cascade);
                b.HasMany(x => x.Managers)
                    .WithMany(x => x.ManagedDepartments)
                    .UsingEntity<Dictionary<string, object>>(
                        "DepartmentManagers",
                        right => right.HasOne<Employee>().WithMany().HasForeignKey("ManagerId").OnDelete(DeleteBehavior.Cascade),
                        left => left.HasOne<Department>().WithMany().HasForeignKey("DepartmentId").OnDelete(DeleteBehavior.Cascade),
                        join =>
                        {
                            join.HasKey("DepartmentId", "ManagerId");
                            join.ToTable("DepartmentManagers");
                        });
                b.HasIndex(nameof(Department.Id), nameof(Department.Name));
                b.HasIndex(x => new { x.CompanyId, x.Name }).IsUnique();
            });

            builder.Entity<EmployeeAvatar>(b =>
            {
                b.HasKey(x => x.Id);

                b.HasOne(x => x.Employee)
                    .WithOne(x => x.Avatar)
                    .HasForeignKey<EmployeeAvatar>(x => x.EmployeeId)
                    .OnDelete(DeleteBehavior.Cascade);

                b.HasIndex(x => x.EmployeeId).IsUnique();
            });

            builder.Entity<Note>(b =>
            {
                b.Property(x => x.Title).HasMaxLength(250);
                b.Property(x => x.NoteType).IsRequired();
            });

            builder.Entity<Employee>(b =>
            {
                b.Property(x => x.HolidayAllowance).IsRequired();
                b.Property(x => x.StartOfEmployment).IsRequired();
                b.Property(x => x.MiddleName).HasMaxLength(100);
                b.Property(x => x.PersonalEmailAddress).HasMaxLength(100);
                b.Property(x => x.WorkPhoneNumber).HasMaxLength(50);
                b.Property(x => x.WorkEmailAddress).IsRequired().HasMaxLength(100);
                b.Property(x => x.PassportNumber).HasMaxLength(9);
                b.Property(x => x.NationalInsuranceNumber).HasMaxLength(9);
                b.Property(x => x.Title).HasConversion<string>().HasMaxLength(10); // .HasConversion(x => (int)x, x => (Title)x);
                b.Property(x => x.Gender).HasConversion<string>().HasMaxLength(10); // .HasConversion(x => (int)x, x => (Gender)x);
                //b.HasOne(x => x.Avatar).WithOne(x => x.Employee).HasForeignKey<EmployeeAvatar>(x => x.EmployeeId);
                b.HasOne(x => x.Company).WithMany(x => x.Employees).HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
                b.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
                b.HasOne(x => x.Manager).WithMany().HasForeignKey(x => x.ManagerId).OnDelete(DeleteBehavior.Restrict);
                b.HasOne(x => x.Address).WithOne();

                b.HasIndex(nameof(Employee.Id), nameof(Employee.WorkEmailAddress)).IsUnique();
                b.HasIndex(nameof(Employee.CompanyId), nameof(Employee.DepartmentId), nameof(Employee.ManagerId));
            });

            base.OnModelCreating(builder);
        }

        public override int SaveChanges()
        {
            var entries = ChangeTracker
                        .Entries()
                        .Where(e => e.Entity is Base && (
                                e.State == EntityState.Added
                                || e.State == EntityState.Modified));

            foreach (var entityEntry in entries)
            {
                if (entityEntry.State == EntityState.Modified)
                {
                    ((Base)entityEntry.Entity).UpdatedDate = DateTime.UtcNow;
                }
                if (entityEntry.State == EntityState.Added)
                {
                    ((Base)entityEntry.Entity).CreatedDate = DateTime.UtcNow;
                    ((Base)entityEntry.Entity).UpdatedDate = DateTime.UtcNow;
                }
            }

            return base.SaveChanges();
        }

        public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            var entries = ChangeTracker
                        .Entries()
                        .Where(e => e.Entity is Base && (
                                e.State == EntityState.Added
                                || e.State == EntityState.Modified));

            foreach (var entityEntry in entries)
            {
                if (entityEntry.State == EntityState.Modified)
                {
                    ((Base)entityEntry.Entity).UpdatedDate = DateTime.UtcNow;
                }

                if (entityEntry.State == EntityState.Added)
                {
                    ((Base)entityEntry.Entity).CreatedDate = DateTime.UtcNow;
                    ((Base)entityEntry.Entity).UpdatedDate = DateTime.UtcNow;
                }
            }

            return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
    }
}