using Microsoft.EntityFrameworkCore;
using SophieHR.Api.Data;
using SophieHR.Api.Interfaces;
using SophieHR.Api.Models;

namespace SophieHR.Api.Services
{
    public class DepartmentService : IDepartmentService
    {
        private readonly ApplicationDbContext _context;
        private ILogger<DepartmentService> _logger;

        public DepartmentService(ApplicationDbContext context, ILogger<DepartmentService> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<Department> CreateDepartment(Department department)
        {
            if (!_context.Companies.Any(x => x.Id == department.CompanyId))
            {
                throw new BadHttpRequestException("Please select an existing company");
            }
            if (_context.Departments.Where(x => x.CompanyId == department.CompanyId && x.Name == department.Name).Any())
            {
                throw new BadHttpRequestException("A Department with this name already exists!");
            }

            department.Managers = await GetManagersForCompany(department.CompanyId, department.Managers.Select(x => x.Id));
            _context.Departments.Add(department);
            await _context.SaveChangesAsync();
            return department;
        }

        public async Task DeleteDepartment(Guid id)
        {
            var department = await _context.Departments.FindAsync(id);
            if (department != null)
            {
                _context.Departments.Remove(department);
                await _context.SaveChangesAsync();
            }
        }

        public async Task<Department> GetDepartmentById(Guid departmentId)
        {
            return await _context.Departments
                .Include(x => x.Company)
                .Include(x => x.Managers)
                .SingleOrDefaultAsync(x => x.Id == departmentId);
        }

        public async Task<ICollection<Department>> GetDepartmentsForCompanyId(Guid companyId)
        {
            return await _context.Departments
                .Include(x => x.Managers)
                .Where(x => x.CompanyId == companyId)
                .ToListAsync();
        }

        public async Task<Department> UpdateDepartment(Guid id, Department departmentDetail)
        {
            var department = await _context.Departments
                .Include(x => x.Managers)
                .SingleOrDefaultAsync(x => x.Id == id);
            if (department == null)
            {
                throw new BadHttpRequestException("Department not found");
            }

            try
            {
                department.Name = departmentDetail.Name;
                department.CompanyId = departmentDetail.CompanyId;
                department.Managers = await GetManagersForCompany(department.CompanyId, departmentDetail.Managers.Select(x => x.Id));
                await _context.SaveChangesAsync();
                return department;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating department");
                throw;
            }
        }

        private async Task<List<Employee>> GetManagersForCompany(Guid companyId, IEnumerable<Guid> managerIds)
        {
            var ids = managerIds.Distinct().ToList();
            if (ids.Count == 0)
            {
                return new List<Employee>();
            }

            var managers = await _context.Employees
                .Where(x => ids.Contains(x.Id) && x.CompanyId == companyId)
                .ToListAsync();
            if (managers.Count != ids.Count)
            {
                throw new BadHttpRequestException("Each department manager must be an employee of the department's company");
            }

            return managers;
        }
    }
}