namespace SophieHR.Api.Models.DTOs.LeaveRequest
{
    public sealed class HolidayBalanceDto
    {
        public Guid EmployeeId { get; init; }
        public DateOnly YearStart { get; init; }
        public DateOnly YearEnd { get; init; }
        public decimal AnnualAllowanceDays { get; init; }
        public decimal UsedDays { get; init; }
        public decimal RemainingDays { get; init; }
    }
}
