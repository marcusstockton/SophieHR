using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SophieHR.Api.Data;
using SophieHR.Api.Hubs;
using SophieHR.Api.Interfaces;
using SophieHR.Api.Models;
using SophieHR.Api.Models.DTOs.LeaveRequest;
using SophieHR.Api.Services;
using System.Security.Claims;

namespace SophieHR.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class LeaveRequestsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ICompanyAccessService _companyAccess;
        private readonly IHubContext<LeaveRequestsHub> _leaveRequestsHub;
        private readonly HolidayBalanceService _holidayBalanceService;

        public LeaveRequestsController(
            ApplicationDbContext context,
            ICompanyAccessService companyAccess,
            IHubContext<LeaveRequestsHub> leaveRequestsHub,
            HolidayBalanceService holidayBalanceService)
        {
            _context = context;
            _companyAccess = companyAccess;
            _leaveRequestsHub = leaveRequestsHub;
            _holidayBalanceService = holidayBalanceService;
        }

        [HttpGet("GetHolidayBalanceForEmployee/{employeeId}")]
        public async Task<ActionResult<HolidayBalanceDto>> GetHolidayBalanceForEmployee(Guid employeeId)
        {
            if (!await _companyAccess.CanAccessEmployeeAsync(User, employeeId))
            {
                return Forbid();
            }

            var balance = await _holidayBalanceService.GetBalanceAsync(employeeId, DateOnly.FromDateTime(DateTime.UtcNow));
            return Ok(balance);
        }

        [HttpGet("GetLeaveTypes")]

        public ActionResult<Dictionary<int, string>> GetLeaveTypes()
        {
            var dict = new Dictionary<int, string>();
            foreach (var name in Enum.GetNames(typeof(LeaveType)))
            {
                dict.Add((int)Enum.Parse(typeof(LeaveType), name), name);
            }
            return Ok(dict);
        }

        // GET: api/LeaveRequests
        [HttpGet("GetLeaveRequestsForEmployee/{employeeId}")]
        public async Task<ActionResult<IEnumerable<LeaveRequest>>> GetLeaveRequestsForEmployee(Guid employeeId)
        {
            if (!await _companyAccess.CanAccessEmployeeAsync(User, employeeId))
            {
                return Forbid();
            }

            var results = await _context.LeaveRequests.Where(x => x.EmployeeId == employeeId).ToListAsync();
            return Ok(results);
        }

        // GET: api/LeaveRequests/5
        [HttpGet("{id}")]
        public async Task<ActionResult<LeaveRequest>> GetLeaveRequest(Guid id)
        {
            if (!await _companyAccess.CanAccessLeaveRequestAsync(User, id))
            {
                return Forbid();
            }

            var leaveRequest = await _context.LeaveRequests.FindAsync(id);

            if (leaveRequest == null)
            {
                //return NotFound();
                var errorMessage = $"Leave Request with Id {id} not found.";
                return Problem(detail: errorMessage, statusCode: StatusCodes.Status404NotFound);

            }

            return leaveRequest;
        }

        // PUT: api/LeaveRequests/5
        // To protect from overposting attacks, see https://go.microsoft.com/fwlink/?linkid=2123754
        [HttpPut("{id}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> PutLeaveRequest(Guid id, LeaveRequest leaveRequest)
        {
            if (id != leaveRequest.Id)
            {
                return Problem(statusCode: StatusCodes.Status400BadRequest);
            }
            if (!await _companyAccess.CanAccessLeaveRequestAsync(User, id))
            {
                return Forbid();
            }

            var existing = await _context.LeaveRequests.FindAsync(id);
            if (existing == null)
            {
                return Problem(statusCode: StatusCodes.Status404NotFound);
            }
            if (existing.EmployeeId != leaveRequest.EmployeeId
                || !await _companyAccess.CanAccessEmployeeAsync(User, existing.EmployeeId))
            {
                return Forbid();
            }

            var validationError = ValidateLeaveRequest(leaveRequest);
            if (validationError != null)
            {
                return Problem(detail: validationError, statusCode: StatusCodes.Status400BadRequest);
            }

            var approvalChanged = existing.Approved != leaveRequest.Approved;
            var leaveDetailsChanged = existing.StartDate != leaveRequest.StartDate
                || existing.EndDate != leaveRequest.EndDate
                || existing.Hours != leaveRequest.Hours
                || existing.NormalHoursPerDay != leaveRequest.NormalHoursPerDay
                || existing.LeaveType != leaveRequest.LeaveType;
            if ((approvalChanged || (existing.Approved && leaveDetailsChanged)) && !CanApproveLeaveRequests(User))
            {
                return Forbid();
            }

            var affectsHolidayBalance = existing.LeaveType == LeaveType.Holiday || leaveRequest.LeaveType == LeaveType.Holiday;
            var balanceChanged = affectsHolidayBalance
                && (approvalChanged || ((existing.Approved || leaveRequest.Approved) && leaveDetailsChanged));
            Guid? approverId = null;
            if (approvalChanged && leaveRequest.Approved)
            {
                if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var parsedApproverId))
                {
                    return Forbid();
                }

                approverId = parsedApproverId;
            }

            existing.StartDate = leaveRequest.StartDate;
            existing.EndDate = leaveRequest.EndDate;
            existing.Hours = leaveRequest.Hours;
            existing.NormalHoursPerDay = leaveRequest.NormalHoursPerDay;
            existing.LeaveType = leaveRequest.LeaveType;
            existing.Comments = leaveRequest.Comments;
            existing.Approved = leaveRequest.Approved;

            if (approvalChanged)
            {
                existing.ApprovedById = existing.Approved ? approverId : null;
            }

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!LeaveRequestExists(id))
                {
                    return Problem(statusCode: StatusCodes.Status404NotFound);
                }

                throw;
            }

            await NotifyManagersAsync(existing, "updated", balanceChanged);
            return NoContent();
        }

        // POST: api/LeaveRequests
        // To protect from overposting attacks, see https://go.microsoft.com/fwlink/?linkid=2123754
        [HttpPost]
        public async Task<ActionResult<LeaveRequest>> PostLeaveRequest(CreateLeaveRequest leaveRequestDto)
        {
            if (!await _companyAccess.CanAccessEmployeeAsync(User, leaveRequestDto.EmployeeId))
            {
                return Forbid();
            }

            if (leaveRequestDto.StartDate > leaveRequestDto.EndDate
                || leaveRequestDto.Hours <= 0
                || leaveRequestDto.NormalHoursPerDay <= 0
                || !Enum.IsDefined(typeof(LeaveType), leaveRequestDto.LeaveType)
                || (leaveRequestDto.Comments?.Length > 250))
            {
                return Problem(detail: "The leave request contains invalid dates, hours, leave type, or comments.", statusCode: StatusCodes.Status400BadRequest);
            }

            var leaveRequest = new LeaveRequest
            {
                Id = Guid.NewGuid(),
                EmployeeId = leaveRequestDto.EmployeeId,
                StartDate = leaveRequestDto.StartDate,
                EndDate = leaveRequestDto.EndDate,
                LeaveType = leaveRequestDto.LeaveType,
                Approved = false,
                NormalHoursPerDay = leaveRequestDto.NormalHoursPerDay,
                Comments = leaveRequestDto.Comments,
                Hours = leaveRequestDto.Hours,
            };

            var overlapsExistingLeave = await _context.LeaveRequests.AnyAsync(x =>
                x.EmployeeId == leaveRequest.EmployeeId
                && x.StartDate <= leaveRequest.EndDate
                && x.EndDate >= leaveRequest.StartDate);
            if (overlapsExistingLeave)
            {
                return Problem(detail: "A Leave Request already exists between these dates.", statusCode: StatusCodes.Status400BadRequest);
            }

            _context.LeaveRequests.Add(leaveRequest);
            await _context.SaveChangesAsync();
            await NotifyManagersAsync(leaveRequest, "submitted", false);

            return CreatedAtAction(nameof(GetLeaveRequest), new { id = leaveRequest.Id }, leaveRequest);
        }

        // DELETE: api/LeaveRequests/5
        [HttpDelete("{id}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> DeleteLeaveRequest(Guid id)
        {
            if (!await _companyAccess.CanAccessLeaveRequestAsync(User, id))
            {
                return Forbid();
            }

            var leaveRequest = await _context.LeaveRequests.FindAsync(id);
            if (leaveRequest == null)
            {
                //return NotFound();
                return Problem(statusCode: StatusCodes.Status404NotFound);

            }

            _context.LeaveRequests.Remove(leaveRequest);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        private async Task NotifyManagersAsync(LeaveRequest leaveRequest, string changeType, bool notifyEmployee)
        {
            var employee = await _context.Employees
                .AsNoTracking()
                .Where(x => x.Id == leaveRequest.EmployeeId)
                .Select(x => new
                {
                    x.Id,
                    x.FirstName,
                    x.LastName,
                    x.ManagerId,
                    x.DepartmentId
                })
                .SingleAsync();

            var recipientIds = new HashSet<Guid>();
            if (employee.ManagerId.HasValue)
            {
                recipientIds.Add(employee.ManagerId.Value);
            }

            if (employee.DepartmentId.HasValue)
            {
                var departmentManagerIds = await _context.Departments
                    .Where(x => x.Id == employee.DepartmentId.Value)
                    .SelectMany(x => x.Managers.Select(manager => manager.Id))
                    .ToListAsync();
                recipientIds.UnionWith(departmentManagerIds);
            }

            HolidayBalanceDto? holidayBalance = null;
            if (notifyEmployee)
            {
                holidayBalance = await _holidayBalanceService.GetBalanceAsync(employee.Id, DateOnly.FromDateTime(DateTime.UtcNow));
                recipientIds.Add(employee.Id);
            }

            if (recipientIds.Count == 0)
            {
                return;
            }

            var notification = new LeaveRequestNotificationDto
            {
                LeaveRequestId = leaveRequest.Id,
                EmployeeId = employee.Id,
                EmployeeName = $"{employee.FirstName} {employee.LastName}".Trim(),
                StartDate = leaveRequest.StartDate,
                EndDate = leaveRequest.EndDate,
                Hours = leaveRequest.Hours,
                NormalHoursPerDay = leaveRequest.NormalHoursPerDay,
                Approved = leaveRequest.Approved,
                LeaveType = leaveRequest.LeaveType,
                ChangeType = changeType,
                HolidayBalance = holidayBalance
            };

            await _leaveRequestsHub.Clients
                .Users(recipientIds.Select(x => x.ToString()))
                .SendAsync("LeaveRequestChanged", notification);
        }

        private static bool CanApproveLeaveRequests(System.Security.Claims.ClaimsPrincipal user) =>
            user.IsInRole("Admin")
            || user.IsInRole("CompanyAdmin")
            || user.IsInRole("HRManager")
            || user.IsInRole("Manager");

        private static string? ValidateLeaveRequest(LeaveRequest leaveRequest)
        {
            if (leaveRequest.StartDate > leaveRequest.EndDate)
            {
                return "The leave request end date must be on or after its start date.";
            }
            if (leaveRequest.Hours <= 0 || leaveRequest.NormalHoursPerDay <= 0)
            {
                return "Leave hours and normal hours per day must be greater than zero.";
            }
            if (!Enum.IsDefined(typeof(LeaveType), leaveRequest.LeaveType))
            {
                return "The leave type is invalid.";
            }
            if (leaveRequest.Comments?.Length > 250)
            {
                return "Comments cannot exceed 250 characters.";
            }

            return null;
        }

        private bool LeaveRequestExists(Guid id)
        {
            return _context.LeaveRequests.Any(e => e.Id == id);
        }
    }
}