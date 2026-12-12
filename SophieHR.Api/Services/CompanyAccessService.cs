using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SophieHR.Api.Data;
using SophieHR.Api.Interfaces;

namespace SophieHR.Api.Services
{
    public class CompanyAccessService : ICompanyAccessService
    {
        private readonly ApplicationDbContext _context;

        public CompanyAccessService(ApplicationDbContext context)
        {
            _context = context;
        }

        public bool IsGlobalAdmin(ClaimsPrincipal user) => user.IsInRole("Admin");

        public async Task<Guid?> GetUserCompanyIdAsync(ClaimsPrincipal user)
        {
            if (!Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            {
                return null;
            }

            return await _context.Employees
                .Where(x => x.Id == userId)
                .Select(x => (Guid?)x.CompanyId)
                .SingleOrDefaultAsync();
        }

        public async Task<bool> CanAccessCompanyAsync(ClaimsPrincipal user, Guid companyId)
        {
            if (IsGlobalAdmin(user))
            {
                return true;
            }

            if (!HasCompanyScopedRole(user))
            {
                return false;
            }

            return await GetUserCompanyIdAsync(user) == companyId;
        }

        public async Task<bool> CanAccessEmployeeAsync(ClaimsPrincipal user, Guid employeeId)
        {
            if (IsGlobalAdmin(user))
            {
                return true;
            }

            var employeeCompanyId = await _context.Employees
                .Where(x => x.Id == employeeId)
                .Select(x => (Guid?)x.CompanyId)
                .SingleOrDefaultAsync();
            if (!employeeCompanyId.HasValue)
            {
                return false;
            }

            if (user.IsInRole("User") && !HasCompanyScopedRole(user))
            {
                return Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
                    && userId == employeeId;
            }

            return await CanAccessCompanyAsync(user, employeeCompanyId.Value);
        }

        public async Task<bool> CanAccessDepartmentAsync(ClaimsPrincipal user, Guid departmentId)
        {
            var companyId = await _context.Departments
                .Where(x => x.Id == departmentId)
                .Select(x => (Guid?)x.CompanyId)
                .SingleOrDefaultAsync();
            return companyId.HasValue && await CanAccessCompanyAsync(user, companyId.Value);
        }

        public async Task<bool> CanAccessCompanyConfigAsync(ClaimsPrincipal user, Guid configId)
        {
            var companyId = await _context.CompanyConfigs
                .Where(x => x.Id == configId)
                .Select(x => (Guid?)x.CompanyId)
                .SingleOrDefaultAsync();
            return companyId.HasValue && await CanAccessCompanyAsync(user, companyId.Value);
        }

        public async Task<bool> CanAccessNoteAsync(ClaimsPrincipal user, Guid noteId)
        {
            var employeeId = await _context.Notes
                .Where(x => x.Id == noteId)
                .Select(x => (Guid?)x.EmployeeId)
                .SingleOrDefaultAsync();
            return employeeId.HasValue && await CanAccessEmployeeAsync(user, employeeId.Value);
        }

        public async Task<bool> CanAccessLeaveRequestAsync(ClaimsPrincipal user, Guid leaveRequestId)
        {
            var employeeId = await _context.LeaveRequests
                .Where(x => x.Id == leaveRequestId)
                .Select(x => (Guid?)x.EmployeeId)
                .SingleOrDefaultAsync();
            return employeeId.HasValue && await CanAccessEmployeeAsync(user, employeeId.Value);
        }

        private static bool HasCompanyScopedRole(ClaimsPrincipal user) =>
            user.IsInRole("CompanyAdmin") || user.IsInRole("HRManager") || user.IsInRole("Manager");
    }
}
