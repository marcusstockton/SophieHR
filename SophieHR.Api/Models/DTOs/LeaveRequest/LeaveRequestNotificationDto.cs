namespace SophieHR.Api.Models.DTOs.LeaveRequest
{
    public sealed class LeaveRequestNotificationDto
    {
        public Guid LeaveRequestId { get; init; }
        public Guid EmployeeId { get; init; }
        public string EmployeeName { get; init; }
        public DateTimeOffset StartDate { get; init; }
        public DateTimeOffset EndDate { get; init; }
        public int Hours { get; init; }
        public int NormalHoursPerDay { get; init; }
        public bool Approved { get; init; }
        public LeaveType LeaveType { get; init; }
        public string ChangeType { get; init; }
        public HolidayBalanceDto? HolidayBalance { get; init; }
    }
}
