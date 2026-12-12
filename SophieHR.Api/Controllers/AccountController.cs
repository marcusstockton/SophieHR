using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Serilog;
using SophieHR.Api.Data;
using SophieHR.Api.Interfaces;
using SophieHR.Api.Models;
using SophieHR.Api.Models.DTOs.Employee;
using SophieHR.Api.Models.DTOs.User;
using SophieHR.Api.Services;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using ApiExplorerSettingsAttribute = Microsoft.AspNetCore.Mvc.ApiExplorerSettingsAttribute;

namespace SophieHR.Api.Controllers
{
    [ApiExplorerSettings(GroupName = "v1")]
    [Route("api/[controller]")]
    [ApiController]
    public class AccountController : ControllerBase
    {
        private readonly JwtSettings jwtSettings;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ApplicationDbContext _context;
        private readonly IEmailSender _emailSender;
        private readonly ILogger<AccountController> _logger;
        private readonly IWebHostEnvironment _environment;
        private readonly ICompanyAccessService _companyAccess;

        public AccountController(JwtSettings jwtSettings, UserManager<ApplicationUser> userManager, ApplicationDbContext context, IEmailSender emailSender, ILogger<AccountController> logger, IWebHostEnvironment environment, ICompanyAccessService companyAccess)
        {
            this.jwtSettings = jwtSettings;
            _userManager = userManager;
            _context = context;
            _emailSender = emailSender;
            _logger = logger;
            _environment = environment;
            _companyAccess = companyAccess;
        }

        [HttpPost]
        [ProducesResponseType(typeof(ProblemDetails), 401)]
        [AllowAnonymous, Produces(typeof(UserTokens))]
        public async Task<IActionResult> GetToken(UserLogins userLogins)
        {

            Log.Information($"{nameof(AccountController)} > {nameof(GetToken)} Finding user with username {userLogins.UserName}");
            var user = await _userManager.FindByNameAsync(userLogins.UserName);
            if (user == null || !await _userManager.CheckPasswordAsync(user, userLogins.Password))
            {
                var pd = new ProblemDetails
                {
                    Title = "Invalid Username or password",
                    Detail = "Invalid Username or password",
                    Status = StatusCodes.Status401Unauthorized,
                    Instance = HttpContext.Request.Path
                };

                return new JsonResult(pd) { StatusCode = pd.Status };
            }

            var roles = await _userManager.GetRolesAsync(user);
            if (roles.Count == 0)
            {
                return Unauthorized();
            }

            var token = await CreateTokenResponseAsync(user, roles[0]);
            await _context.SaveChangesAsync();

            _logger.LogInformation("{Controller} Generated access and refresh tokens for {UserName}", nameof(AccountController), token.UserName);
            return Ok(token);

        }

        /// <summary>
        /// Registers a new User account
        /// </summary>
        /// <param name="userData"></param>
        /// <returns>JWT Auth token</returns>
        [ProducesResponseType(typeof(ProblemDetails), 400)]
        [HttpPost, Route("RegisterNewAdminUser"), Authorize(Roles = "Admin"), Produces(typeof(UserTokens))]
        public async Task<IActionResult> RegisterNewAdminUser(RegisterUserDto userData)
        {
            _logger.LogInformation($"{nameof(AccountController)} > {nameof(RegisterNewAdminUser)} Registering New Admin User");
            if (!ModelState.IsValid)
            {
                _logger.LogError($"{nameof(AccountController)} Invalid form data passed in.");
                return new JsonResult(new ValidationProblemDetails(ModelState)) { StatusCode = 400 };
            }

            var user = new ApplicationUser
            {
                Email = userData.EmailAddress,
                FirstName = userData.FirstName,
                LastName = userData.LastName,
                UserName = userData.EmailAddress,
            };
            var existingUser = await _userManager.FindByEmailAsync(user.Email);
            if (existingUser != null)
            {
                var pd = new ProblemDetails
                {
                    Title = "Existing User",
                    Detail = "A User with that email address already exists in the system.",
                    Status = StatusCodes.Status400BadRequest,
                    Instance = HttpContext.Request.Path
                };

                return new JsonResult(pd) { StatusCode = pd.Status };
            }

            var result = await _userManager.CreateAsync(user, userData.Password);
            if (result == IdentityResult.Success)
            {
                // Add the newly created user to the Admin role
                var addRoleResult = await _userManager.AddToRoleAsync(user, "Admin");
                if (!addRoleResult.Succeeded)
                {
                    var pd = new ProblemDetails
                    {
                        Title = "Role assignment failed",
                        Detail = string.Join("; ", addRoleResult.Errors.Select(e => e.Description)),
                        Status = StatusCodes.Status500InternalServerError,
                        Instance = HttpContext.Request.Path
                    };

                    return new JsonResult(pd) { StatusCode = pd.Status };
                }

                var token = await CreateTokenResponseAsync(user, "Admin");
                await _context.SaveChangesAsync();

                await _emailSender.SendEmailAsync(user.Email, "New User Registered", 
                    "You have had a user registered with this email address. Gratz!");
                
                return CreatedAtAction(nameof(GetToken), new { userName = user.UserName }, token);
            }
            else
            {
                var pd = new ProblemDetails
                {   
                    Title = "Existing User",
                    Detail = "A User with that email address already exists in the system.",
                    Status = StatusCodes.Status400BadRequest,
                    Instance = HttpContext.Request.Path
                };

                return new JsonResult(pd) { StatusCode = pd.Status };
            }

        }

        [HttpPost("refresh")]
        [AllowAnonymous]
        [ProducesResponseType(typeof(UserTokens), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> Refresh([FromBody] RefreshTokenRequest request)
        {
            var tokenHash = HashRefreshToken(request.RefreshToken);
            var storedToken = await _context.RefreshTokens.SingleOrDefaultAsync(x => x.TokenHash == tokenHash);
            if (storedToken == null)
            {
                return Unauthorized();
            }

            if (storedToken.RevokedAtUtc.HasValue)
            {
                await RevokeTokenFamilyAsync(storedToken.FamilyId);
                return Unauthorized();
            }

            var now = DateTime.UtcNow;
            if (storedToken.ExpiresAtUtc <= now)
            {
                return Unauthorized();
            }

            var user = await _userManager.FindByIdAsync(storedToken.UserId.ToString());
            if (user == null)
            {
                return Unauthorized();
            }

            var roles = await _userManager.GetRolesAsync(user);
            if (roles.Count == 0)
            {
                return Unauthorized();
            }

            var response = await CreateTokenResponseAsync(user, roles[0], storedToken.FamilyId);
            storedToken.RevokedAtUtc = now;
            storedToken.ReplacedByTokenHash = HashRefreshToken(response.RefreshToken);
            storedToken.ConcurrencyStamp = Guid.NewGuid();

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                _context.ChangeTracker.Clear();
                await RevokeTokenFamilyAsync(storedToken.FamilyId);
                return Unauthorized();
            }

            return Ok(response);
        }

        [HttpPost("revoke")]
        [AllowAnonymous]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> Revoke([FromBody] RefreshTokenRequest request)
        {
            var tokenHash = HashRefreshToken(request.RefreshToken);
            var storedToken = await _context.RefreshTokens.SingleOrDefaultAsync(x => x.TokenHash == tokenHash);
            if (storedToken != null)
            {
                await RevokeTokenFamilyAsync(storedToken.FamilyId);
            }

            return NoContent();
        }

        /// <summary>
        /// Get List of UserAccounts
        /// </summary>
        /// <returns>List Of UserAccounts</returns>
        [HttpGet("GetListOfUsers")]
        [Produces(typeof(List<EmployeeListDto>))]
        [Authorize(Roles = "Admin, Manager")]
        public async Task<IActionResult> GetListAsync()
        {
            var query = _context.Employees.AsNoTracking().AsQueryable();
            if (User.IsInRole("Manager") && !_companyAccess.IsGlobalAdmin(User))
            {
                var managerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                var companyId = await _companyAccess.GetUserCompanyIdAsync(User);
                if (!Guid.TryParse(managerId, out var parsedManagerId) || !companyId.HasValue)
                {
                    return Forbid();
                }

                query = query.Where(x => x.ManagerId == parsedManagerId && x.CompanyId == companyId.Value);
            }
            var results = await query.Select(x => new EmployeeListDto
            {
                Id = x.Id,
                FirstName = x.FirstName,
                LastName = x.LastName,
                WorkEmailAddress = x.WorkEmailAddress,
                DepartmentId = x.Department == null ? Guid.Empty : x.Department.Id,
                CompanyId = x.CompanyId,
                Company = x.Company == null ? null : new Models.DTOs.Company.CompanyIdNameDto
                {
                    Id = x.Company.Id,
                    Name = x.Company.Name
                },
                Address = x.Address == null ? null : new EmployeeAddress
                {
                    Line1 = x.Address.Line1,
                    Line2 = x.Address.Line2,
                    Postcode = x.Address.Postcode
                },
                DateOfBirth = x.DateOfBirth,
                HolidayAllowance = x.HolidayAllowance,
                JobTitle = x.JobTitle,
                MiddleName = x.MiddleName,
                PersonalEmailAddress = x.PersonalEmailAddress,
                StartOfEmployment = x.StartOfEmployment,
                PersonalMobileNumber = x.PersonalMobileNumber,
                WorkMobileNumber = x.WorkMobileNumber,
                WorkPhoneNumber = x.WorkPhoneNumber
            }).ToListAsync();

            return Ok(results);
        }

        [HttpGet("GetListOfManagers")] // ToDo - delete!
        [Produces(typeof(List<string>))]
        [AllowAnonymous]
        public async Task<IActionResult> GetListOfManagersAsync()
        {
            if (!_environment.IsDevelopment())
            {
                return NotFound();
            }

            _logger.LogInformation($"{nameof(GetListOfManagersAsync)} Called");
            var managers = await _userManager.GetUsersInRoleAsync("Manager");

            var results = managers.Select(x => x.UserName).ToList();

            return Ok(results);
        }

        [HttpGet("GetListOfCompanyAdmin")] // ToDo - delete!
        [Produces(typeof(List<string>))]
        [AllowAnonymous]
        public async Task<IActionResult> GetListOfCompanyAdminsAsync()
        {
            if (!_environment.IsDevelopment())
            {
                return NotFound();
            }

            _logger.LogInformation($"{nameof(GetListOfCompanyAdminsAsync)} Called");
            var companyAdmins = await _userManager.GetUsersInRoleAsync("CompanyAdmin");

            return Ok(companyAdmins.Select(x => x.UserName).ToList());
        }

        private async Task<UserTokens> CreateTokenResponseAsync(ApplicationUser user, string role, Guid? familyId = null)
        {
            var userExtra = await _context.Employees
                .Where(x => x.Id == user.Id)
                .Select(x => new { x.CompanyId, x.DepartmentId })
                .FirstOrDefaultAsync();

            var response = JwtHelpers.JwtHelpers.GenTokenkey(new UserTokens
            {
                Email = user.Email,
                UserName = user.UserName,
                Id = user.Id,
                Role = role,
                CompanyId = userExtra?.CompanyId,
                DepartmentId = userExtra?.DepartmentId
            }, jwtSettings);

            var rawRefreshToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
            var now = DateTime.UtcNow;
            var refreshToken = new RefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                FamilyId = familyId ?? Guid.NewGuid(),
                TokenHash = HashRefreshToken(rawRefreshToken),
                CreatedAtUtc = now,
                ExpiresAtUtc = now.AddDays(jwtSettings.RefreshTokenLifetimeDays),
                ConcurrencyStamp = Guid.NewGuid()
            };

            _context.RefreshTokens.Add(refreshToken);
            response.RefreshToken = rawRefreshToken;
            response.RefreshTokenExpiresAt = refreshToken.ExpiresAtUtc;
            return response;
        }

        private async Task RevokeTokenFamilyAsync(Guid familyId)
        {
            var now = DateTime.UtcNow;
            var concurrencyStamp = Guid.NewGuid();
            await _context.RefreshTokens
                .Where(x => x.FamilyId == familyId && x.RevokedAtUtc == null)
                .ExecuteUpdateAsync(updates => updates
                    .SetProperty(x => x.RevokedAtUtc, now)
                    .SetProperty(x => x.ConcurrencyStamp, concurrencyStamp));
        }

        private static string HashRefreshToken(string refreshToken)
        {
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)));
        }
    }
}