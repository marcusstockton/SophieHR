#nullable disable

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Distributed;
using SophieHR.Api.Extensions;
using SophieHR.Api.Interfaces;
using SophieHR.Api.Models;
using SophieHR.Api.Models.DTOs.Employee;
using SophieHR.Api.Services;
using System.Globalization;
using System.Security.Claims;

namespace SophieHR.Api.Controllers
{
    [ApiExplorerSettings(GroupName = "v1")]
    [Route("api/[controller]")]
    [ApiController]
    //[Authorize(Policy = "CompanyManagement")]
    public class EmployeesController : ControllerBase
    {
        private static readonly IReadOnlyDictionary<string, int> RoleHierarchy = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["Admin"] = 4,
            ["CompanyAdmin"] = 3,
            ["HRManager"] = 2,
            ["Manager"] = 1,
            ["User"] = 0
        };

        private readonly IEmployeeService _context;
        private readonly ILogger<EmployeesController> _logger;
        private readonly IJobTitleService _jobTitleService;
        private readonly IDistributedCache _cache;
        private readonly ICompanyAccessService _companyAccess;

        public EmployeesController(IEmployeeService context, ILogger<EmployeesController> logger, IJobTitleService jobTitleService, IDistributedCache cache, ICompanyAccessService companyAccess)
        {
            _context = context;
            _logger = logger;
            _jobTitleService = jobTitleService;
            _cache = cache;
            _companyAccess = companyAccess;
        }

        // GET: api/Employees
        [Authorize(Policy = "CompanyManagement")]
        [HttpGet("get-by-company/{companyId}")]
        [Produces(typeof(IEnumerable<EmployeeListDto>))]
        public async Task<ActionResult<IEnumerable<EmployeeListDto>>> GetEmployeesForCompanyId(Guid companyId)
        {
            _logger.LogInformation($"{nameof(EmployeesController)} > {nameof(GetEmployeesForCompanyId)} getting employees for company {companyId}");
            if (!await _companyAccess.CanAccessCompanyAsync(User, companyId))
            {
                return Forbid();
            }

            var cacheKey = $"employees-for-{companyId}";
            var cacheOptions = new DistributedCacheEntryOptions()
                .SetAbsoluteExpiration(TimeSpan.FromMinutes(5))
                .SetSlidingExpiration(TimeSpan.FromMinutes(2));

            var employeeList = await _cache.GetOrSetAsync(cacheKey, async () => {
                _logger.LogInformation($"Cache miss. Fetching data for key: {cacheKey} from database.");
                return await _context.GetEmployeesForCompanyId(companyId);
            }, cacheOptions);


            //var employeeList = await _context.GetEmployeesForCompanyId(companyId);

            return Ok(employeeList);
        }

        [Authorize(Policy = "CompanyManagement")]
        [HttpGet("list-of-managers-for-company/{companyId}")]
        [Produces(typeof(IEnumerable<EmployeeListDto>))]
        public async Task<ActionResult<IEnumerable<EmployeeListDto>>> GetManagersForCompanyId(Guid companyId)
        {
            _logger.LogInformation($"{nameof(EmployeesController)} > {nameof(GetManagersForCompanyId)} Getting managers for company id {companyId}");
            if (!await _companyAccess.CanAccessCompanyAsync(User, companyId))
            {
                return Forbid();
            }

            // If user is a manager, just return them....
            if (User.IsInRole("Manager"))
            {
                var username = User.FindFirstValue(ClaimTypes.Name);
                var user = await _context.GetEmployeeByUsername(username);
                var result = new List<EmployeeListDto>
                {
                    new EmployeeListDto { Id = user.Id, FirstName = user.FirstName, LastName = user.LastName }
                };
                return Ok(result);
            }

            var managers = await _context.GetManagersForCompanyId(companyId);

            return Ok(managers);
        }

        [HttpGet("list-of-employees-for-manager/{managerId}")]
        [Produces(typeof(IEnumerable<EmployeeListDto>))]
        public async Task<ActionResult<IEnumerable<EmployeeListDto>>> GetEmployeesForManager(Guid managerId)
        {
            _logger.LogInformation($"{nameof(EmployeesController)} > {nameof(GetEmployeesForManager)} Getting employees for manager id {managerId}");
            if (!await _companyAccess.CanAccessEmployeeAsync(User, managerId))
            {
                return Forbid();
            }

            var cacheKey = $"employees-for-{managerId}";
            var cacheOptions = new DistributedCacheEntryOptions()
                .SetAbsoluteExpiration(TimeSpan.FromMinutes(5))
                .SetSlidingExpiration(TimeSpan.FromMinutes(2));

            var employees = await _cache.GetOrSetAsync(cacheKey, async () => {
                _logger.LogInformation($"Cache miss. Fetching data for key: {cacheKey} from database.");
                return await _context.GetEmployeesForManager(managerId);
            }, cacheOptions);

            return Ok(employees);
        }

        // GET: api/Employees/5
        [HttpGet("get-by-id/{id}"), Authorize(Roles = "Admin, Manager, User, CompanyAdmin")]
        [Produces(typeof(EmployeeDetailDto)), ProducesResponseType(StatusCodes.Status404NotFound)]
        //[Authorize(Policy = "CompanyManagement")]
        public async Task<ActionResult<EmployeeDetailDto>> GetEmployee(Guid id)
        {
            _logger.LogInformation($"{nameof(EmployeesController)} > {nameof(GetEmployee)} Getting employees by id {id}");
            if (!await _companyAccess.CanAccessEmployeeAsync(User, id))
            {
                return Forbid();
            }

            var employee = await _context.GetEmployeeById(id, User);

            if (employee == null)
            {
                _logger.LogInformation($"No employee found by id {id}");
                return Problem(detail: "No employee found by id {id}", statusCode: StatusCodes.Status404NotFound);
            }

            return Ok(employee);
        }

        [HttpPost("{id}/upload-avatar")]
        [Consumes("multipart/form-data")]
        [Produces(typeof(EmployeeAvatar)), ProducesResponseType(StatusCodes.Status200OK), ProducesResponseType(StatusCodes.Status404NotFound)]
        [RequestFormLimits(MultipartBodyLengthLimit = 5000000)] // Limit to 5mb
        public async Task<ActionResult<EmployeeAvatar>> UploadAvatar(Guid id, IFormFile avatar)
        {
            _logger.LogInformation($"{nameof(EmployeesController)} > {nameof(UploadAvatar)} Uploading avatar for employee id {id}");
            if (!await _companyAccess.CanAccessEmployeeAsync(User, id))
            {
                return Forbid();
            }

            if (avatar != null)
            {
                var employeeAvatar = await _context.UploadAvatarToEmployee(id, avatar);
                return Ok(employeeAvatar);
            }
            return Problem(detail: "No File", statusCode: StatusCodes.Status400BadRequest);
        }

        // PUT: api/Employees/5
        // To protect from overposting attacks, see https://go.microsoft.com/fwlink/?linkid=2123754
        [HttpPut("{id}"), Produces(typeof(EmployeeDetailDto))]
        [ProducesResponseType(StatusCodes.Status200OK), ProducesResponseType(StatusCodes.Status404NotFound), ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<EmployeeDetailDto>> PutEmployee([FromRoute] Guid id, [FromBody] EmployeeDetailDto employeeDetail)
        {
            _logger.LogInformation($"{nameof(EmployeesController)} > {nameof(PutEmployee)} Updating employee {employeeDetail}");
            if (id != employeeDetail.Id)
            {
                return Problem(statusCode: StatusCodes.Status400BadRequest, detail: "The provided employee ID does not match the route ID.");
            }
            var userid = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if ((!User.IsInRole("Admin") && userid == id.ToString())) // Admin user can...
            {
                return Problem(detail: "Cannot update your own record", statusCode: StatusCodes.Status400BadRequest);
            }
            if (!await _companyAccess.CanAccessEmployeeAsync(User, id)
                || (employeeDetail.CompanyId.HasValue && !await _companyAccess.CanAccessCompanyAsync(User, employeeDetail.CompanyId.Value)))
            {
                return Forbid();
            }

            var employee = await _context.UpdateEmployee(employeeDetail);
            if (employee == null)
            {
                return StatusCode(500);
            }

            return Ok(employee);
        }

        // POST: api/Employees
        [Authorize(Roles = "Admin, Manager, CompanyAdmin, HRManager")]
        [HttpPost("create-employee")]
        [ProducesResponseType(StatusCodes.Status201Created), ProducesResponseType(StatusCodes.Status400BadRequest), Produces(typeof(EmployeeDetailDto))]
        public async Task<ActionResult<EmployeeDetailDto>> CreateEmployee([FromBody] EmployeeCreateDto employeeDto, [FromQuery] string role = "User")
        {
            _logger.LogInformation("{Controller} creating employee account", nameof(EmployeesController));
            if (!await _companyAccess.CanAccessCompanyAsync(User, employeeDto.CompanyId))
            {
                return Forbid();
            }

            if (!RoleHierarchy.TryGetValue(role?.Trim() ?? string.Empty, out var targetRoleRank))
            {
                return BadRequest(new ProblemDetails
                {
                    Title = "Invalid role",
                    Detail = "The requested role is not supported.",
                    Status = StatusCodes.Status400BadRequest
                });
            }

            var creatorRoleRank = RoleHierarchy
                .Where(x => User.IsInRole(x.Key))
                .Select(x => x.Value)
                .DefaultIfEmpty(-1)
                .Max();

            if (targetRoleRank >= creatorRoleRank)
            {
                return Forbid();
            }

            var canonicalRole = RoleHierarchy.Single(x => x.Value == targetRoleRank &&
                string.Equals(x.Key, role.Trim(), StringComparison.OrdinalIgnoreCase)).Key;

            if (creatorRoleRank == RoleHierarchy["Manager"])
            {
                if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var managerId))
                {
                    return Forbid();
                }

                employeeDto.ManagerId = managerId.ToString();
            }
            else if (targetRoleRank == RoleHierarchy["User"] && !User.IsInRole("CompanyAdmin"))
            {
                if (!Guid.TryParse(employeeDto.ManagerId, out var managerId))
                {
                    ModelState.AddModelError(nameof(employeeDto.ManagerId), "A valid manager ID is required.");
                    return ValidationProblem(ModelState);
                }
            }

            try
            {
                var employee = await _context.CreateEmployee(employeeDto, canonicalRole);
                await _cache.RefreshAsync($"employees-for-{employee.CompanyId}");
                await _cache.RefreshAsync($"employees-for-{employee.ManagerId}");
                await _cache.RefreshAsync($"employee_count_{employee.CompanyId}"); 
                return CreatedAtAction(nameof(GetEmployee), new { id = employee.Id }, employee);
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "Employee account creation was rejected by validation");
                return BadRequest(new ProblemDetails
                {
                    Title = "Unable to create employee account",
                    Detail = ex.Message,
                    Status = StatusCodes.Status400BadRequest
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to create employee account");
                return Problem(statusCode: StatusCodes.Status500InternalServerError, detail: "Unable to create the employee account.");
            }
        }

        // DELETE: api/Employees/5
        [HttpDelete("{id}")]
        [ProducesResponseType(StatusCodes.Status204NoContent), ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> DeleteEmployee(Guid id)
        {
            _logger.LogInformation($"{nameof(EmployeesController)} > {nameof(DeleteEmployee)} deleting employee {id}");
            if (!await _companyAccess.CanAccessEmployeeAsync(User, id))
            {
                return Forbid();
            }

            var employee = await _context.GetEmployeeById(id, User);
            if (employee == null)
            {
                return NotFound();
            }

            await _context.DeleteEmployee(id);

            await _cache.RefreshAsync($"employees-for-{employee.CompanyId}"); // Refresh the cache for the company employees list
            await _cache.RefreshAsync($"employees-for-{employee.ManagerId}"); // Refresh the cache for the manager employees list

            return NoContent();
        }

        [HttpGet("GetTitles")]
        [Produces(typeof(List<string>))]
        [ResponseCache(Duration = 60, Location = ResponseCacheLocation.Any, NoStore = false)]
        public async Task<ActionResult<List<string>>> GetTitles()
        {
            _logger.LogInformation($"{nameof(EmployeesController)} > {nameof(GetTitles)} getting titles");

            var cacheKey = $"titles";
            var cacheOptions = new DistributedCacheEntryOptions()
                .SetAbsoluteExpiration(TimeSpan.FromMinutes(5))
                .SetSlidingExpiration(TimeSpan.FromMinutes(2));

            var titles = await _cache.GetOrSetAsync(cacheKey, async () => {
                _logger.LogInformation($"Cache miss. Fetching data for key: {cacheKey} from database.");
                return _context.GetTitles();
            }, cacheOptions);

            return Ok(titles);
        }

        [HttpGet("job-title-autocomplete")]
        [Produces(typeof(List<string>))]
        public async Task<ActionResult> JobTitleAutoComplete(string jobTitle)
        {
            _logger.LogInformation($"{nameof(JobTitleAutoComplete)} finding job titles with {jobTitle}");
            var jobTitles = await _jobTitleService.JobTitlesAsync();

            var jobTitlesFiltered = jobTitles.Where(x => x.Contains(jobTitle, StringComparison.CurrentCultureIgnoreCase)).Select(x => CultureInfo.CurrentCulture.TextInfo.ToTitleCase(x)).ToList();
            return Ok(jobTitlesFiltered);
        }

        [HttpGet("get-roles")]
        [Produces(typeof(List<string>))]
        public async Task<ActionResult<List<string>>> GetRoles()
        {
            _logger.LogInformation($"{nameof(EmployeesController)} > {nameof(GetRoles)} getting roles");
            var roles = await _context.GetRoles();
            return Ok(roles);
        }
    }
}