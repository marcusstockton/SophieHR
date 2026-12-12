using System.Security.Claims;

namespace SophieHR.Api.Interfaces
{
    public interface ICompanyAccessService
    {
        bool IsGlobalAdmin(ClaimsPrincipal user);
        Task<Guid?> GetUserCompanyIdAsync(ClaimsPrincipal user);
        Task<bool> CanAccessCompanyAsync(ClaimsPrincipal user, Guid companyId);
        Task<bool> CanAccessEmployeeAsync(ClaimsPrincipal user, Guid employeeId);
        Task<bool> CanAccessDepartmentAsync(ClaimsPrincipal user, Guid departmentId);
        Task<bool> CanAccessCompanyConfigAsync(ClaimsPrincipal user, Guid configId);
        Task<bool> CanAccessNoteAsync(ClaimsPrincipal user, Guid noteId);
        Task<bool> CanAccessLeaveRequestAsync(ClaimsPrincipal user, Guid leaveRequestId);
    }
}
