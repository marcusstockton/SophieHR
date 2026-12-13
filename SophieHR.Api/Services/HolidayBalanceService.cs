using Microsoft.EntityFrameworkCore;
using SophieHR.Api.Data;
using SophieHR.Api.Models.DTOs.LeaveRequest;

namespace SophieHR.Api.Services
{
    public sealed class HolidayBalanceService
    {
        private readonly ApplicationDbContext _context;

        public HolidayBalanceService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<HolidayBalanceDto> GetBalanceAsync(Guid employeeId, DateOnly asOfDate)
        {
            var employee = await _context.Employees
                .AsNoTracking()
                .Where(x => x.Id == employeeId)
                .Select(x => new
                {
                    x.HolidayAllowance,
                    YearEnd = x.Company.CompanyConfig == null ? 0 : x.Company.CompanyConfig.YearEnd
                })
                .SingleOrDefaultAsync();

            if (employee == null)
            {
                throw new KeyNotFoundException($"Employee {employeeId} was not found.");
            }

            var period = HolidayYearPeriod.ForDate(asOfDate, employee.YearEnd);
            var periodStart = new DateTimeOffset(period.StartDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            var periodEndExclusive = new DateTimeOffset(period.EndDate.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            // Requests store aggregate hours, so each request is charged to the year containing its start date.
            var approvedHolidayRequests = await _context.LeaveRequests
                .AsNoTracking()
                .Where(x => x.EmployeeId == employeeId
                    && x.Approved
                    && x.LeaveType == Models.LeaveType.Holiday
                    && x.StartDate >= periodStart
                    && x.StartDate < periodEndExclusive)
                .ToListAsync();

            decimal usedDays = 0;
            foreach (var request in approvedHolidayRequests)
            {
                if (request.Hours <= 0 || request.NormalHoursPerDay <= 0)
                {
                    throw new InvalidOperationException($"Approved leave request {request.Id} has invalid hours and cannot be included in the holiday balance.");
                }

                usedDays += request.Hours / (decimal)request.NormalHoursPerDay;
            }

            var annualAllowanceDays = (decimal)employee.HolidayAllowance;
            return new HolidayBalanceDto
            {
                EmployeeId = employeeId,
                YearStart = period.StartDate,
                YearEnd = period.EndDate,
                AnnualAllowanceDays = annualAllowanceDays,
                UsedDays = usedDays,
                RemainingDays = annualAllowanceDays - usedDays
            };
        }
    }

    public readonly record struct HolidayYearPeriod(DateOnly StartDate, DateOnly EndDate)
    {
        public static HolidayYearPeriod ForDate(DateOnly asOfDate, int yearEnd)
        {
            var day = yearEnd / 100;
            var month = yearEnd % 100;
            if (month < 1 || month > 12 || day < 1 || day > DateTime.DaysInMonth(2000, month))
            {
                throw new InvalidOperationException("The company's YearEnd must be set to a valid date in DDMM format before calculating holiday balances.");
            }

            var yearEndDate = GetYearEndDate(asOfDate.Year, month, day);
            if (yearEndDate < asOfDate)
            {
                yearEndDate = GetYearEndDate(asOfDate.Year + 1, month, day);
            }

            return new HolidayYearPeriod(yearEndDate.AddYears(-1).AddDays(1), yearEndDate);
        }

        private static DateOnly GetYearEndDate(int year, int month, int day) =>
            new(year, month, Math.Min(day, DateTime.DaysInMonth(year, month)));
    }
}
