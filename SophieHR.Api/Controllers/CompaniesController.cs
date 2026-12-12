#nullable disable
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Distributed;
using SophieHR.Api.Extensions;
using SophieHR.Api.Interfaces;
using SophieHR.Api.Models;
using SophieHR.Api.Models.DTOs.Company;
using System.Security.Claims;

namespace SophieHR.Api.Controllers
{
    [ApiExplorerSettings(GroupName = "v1")]
    [Route("api/[controller]")]
    [Produces("application/json")]
    [ApiController]
    [Authorize]
    public class CompaniesController : ControllerBase
    {
        private readonly ILogger<CompaniesController> _logger;
        private readonly ICompanyService _companyService;
        private readonly IEmployeeService _employeeService;
        private readonly ICompanyAccessService _companyAccess;
        private readonly IDistributedCache _cache;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public CompaniesController(ILogger<CompaniesController> logger, ICompanyService companyService, IEmployeeService employeeService, ICompanyAccessService companyAccess, IDistributedCache cache, IHttpContextAccessor httpContextAccessor)
        {
            _logger = logger;
            _companyService = companyService;
            _employeeService = employeeService;
            _companyAccess = companyAccess;
            _cache = cache;
            _httpContextAccessor = httpContextAccessor;
        }

        // GET: api/Companies
        [HttpGet, Authorize(Roles = "Admin"), Produces(typeof(IEnumerable<CompanyDetailNoLogo>))]
        public async Task<ActionResult<IEnumerable<CompanyDetailNoLogo>>> GetCompanies()
        {
            _logger.LogInformation($"{nameof(CompaniesController)} Getting companies for admin user");

            var cacheKey = "companies";
            var cacheOptions = new DistributedCacheEntryOptions()
                .SetAbsoluteExpiration(TimeSpan.FromMinutes(20))
                .SetSlidingExpiration(TimeSpan.FromMinutes(2));

            var companies = await _cache.GetOrSetAsync(cacheKey, async () => {
                _logger.LogInformation($"Cache miss. Fetching data for key: {cacheKey} from database.");
                return await _companyService.GetAllCompaniesNoLogoAsync();
            }, cacheOptions);

            return Ok(companies);
        }

        [HttpGet("GetCompanyNamesForSelect"), Authorize(Policy = "CompanyManagement"), Produces(typeof(IEnumerable<KeyValuePair<Guid, string>>))]
        public async Task<ActionResult<IEnumerable<KeyValuePair<Guid, string>>>> GetCompanyNames()
        {
            _logger.LogInformation($"{nameof(CompaniesController)} Getting company names");

            var userId = _httpContextAccessor.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
            var isGlobalAdmin = _companyAccess.IsGlobalAdmin(User);
            var cacheKey = $"companyNames-{userId}";
            var cacheOptions = new DistributedCacheEntryOptions()
                .SetAbsoluteExpiration(TimeSpan.FromMinutes(20))
                .SetSlidingExpiration(TimeSpan.FromMinutes(2));

            var companyNames = await _cache.GetOrSetAsync(cacheKey, async () =>
            {
                _logger.LogInformation($"Cache miss. Fetching data for key: {cacheKey} from database.");
                return await _companyService.GetCompanyNamesAsync(User.Identity.Name, !isGlobalAdmin);
            }, cacheOptions);


            return Ok(companyNames);
        }

        [HttpGet("GetManagersForSelect/{companyId}"), Authorize(Policy = "CompanyManagement"), Produces(typeof(IEnumerable<ManagerSelectDto>))]
        public async Task<ActionResult<IEnumerable<ManagerSelectDto>>> GetManagersForSelect(Guid companyId)
        {
            _logger.LogInformation("{Controller} Getting managers for company {CompanyId}", nameof(CompaniesController), companyId);
            if (!await _companyAccess.CanAccessCompanyAsync(User, companyId))
            {
                return Forbid();
            }

            var managers = await _employeeService.GetManagersForCompanyId(companyId);
            var results = managers.Select(manager => new ManagerSelectDto
            {
                ManagerId = manager.Id,
                Name = $"{manager.FirstName} {manager.LastName}".Trim()
            });

            return Ok(results);
        }

        // GET: api/Companies/5
        [HttpGet("{id}"), Produces(typeof(CompanyDetailDto)), ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<CompanyDetailDto>> GetCompany(Guid id)
        {
            _logger.LogInformation($"{nameof(CompaniesController)} Getting company with id {id}");
            if (!await _companyAccess.CanAccessCompanyAsync(User, id))
            {
                return Forbid();
            }

            var cacheKey = $"company:{id}";
            var company = await _cache.GetOrSetAsync(cacheKey,
            async () =>
            {
                _logger.LogInformation($"Cache miss. Fetching data for key: {cacheKey} from database.");
                return await _companyService.GetCompanyById(id);
            })!;

            if (company == null)
            {
                var error = $"Unable to find company with id {id}";
                _logger.LogWarning($"{nameof(CompaniesController)} {error}");
                //return NotFound(error);
                return Problem(
                    type: $"https://httpstatuses.com/404",
                    title: "Company not found",
                    detail: error,
                    statusCode: StatusCodes.Status404NotFound);
            }

            return Ok(company);
        }

        [HttpPost("{id}/upload-logo"), Authorize(Policy = "CompanyManagement")]
        [RequestFormLimits(MultipartBodyLengthLimit = 1000000)] // Limit to 1mb logo
        public async Task<IActionResult> UploadLogo(Guid id, IFormFile logo)
        {
            _logger.LogInformation($"{nameof(CompaniesController)} Uploading logo for company with id {id}");
            if (!await _companyAccess.CanAccessCompanyAsync(User, id))
            {
                return Forbid();
            }

            var response = await _companyService.UploadLogoForCompanyAsync(id, logo);
            if (response.IsSuccessStatusCode)
            {
                await _cache.RemoveAsync("companies");
                await _cache.RemoveAsync("companyNames");
                await _cache.RemoveAsync($"company:{id}");
                return Ok(response);
            }
            _logger.LogError($"{nameof(CompaniesController)} Error uploading logo for company with id {id}. Response: {response.Content.ReadAsStringAsync().Result}");
            //return BadRequest(response);
            return Problem(
                type: $"https://httpstatuses.com/400",
                title: "Logo Upload Error",
                detail: $"Error uploading logo for company with id {id}. Response: {response.Content.ReadAsStringAsync().Result}",
                statusCode: StatusCodes.Status400BadRequest);
        }

        // PUT: api/Companies/5
        // To protect from overposting attacks, see https://go.microsoft.com/fwlink/?linkid=2123754
        [HttpPut("{id}"), Authorize(Policy = "CompanyManagement")]
        public async Task<IActionResult> PutCompany(Guid id, CompanyDetailNoLogo companyDetail)
        {
            _logger.LogInformation($"{nameof(CompaniesController)} Updating company with id {id}");
            if (!await _companyAccess.CanAccessCompanyAsync(User, id))
            {
                return Forbid();
            }

            await _cache.RemoveAsync("companies");
            await _cache.RemoveAsync("companyNames");
            await _cache.RemoveAsync($"company:{id}");
            
            return Ok(await _companyService.UpdateCompanyAsync(id, companyDetail));
        }

        // POST: api/Companies
        // To protect from overposting attacks, see https://go.microsoft.com/fwlink/?linkid=2123754
        [HttpPost, Authorize(Roles = "Admin")]
        [ProducesResponseType(typeof(CompanyDetailDto), StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> PostCompany(CompanyCreateDto companyDto)
        {
            _logger.LogInformation($"{nameof(CompaniesController)} Creating a new company with name {companyDto.Name}");
            try
            {
                var result = await _companyService.CreateNewCompanyAsync(companyDto);
                await _cache.RemoveAsync("companies");
                await _cache.RemoveAsync("companyNames");
                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"{nameof(CompaniesController)} Error creating a new company with name {companyDto.Name}");
                //return BadRequest(ex);
                return Problem(
                    type: $"https://httpstatuses.com/500",
                    title: "Something went wrong our end.",
                    detail: $"Error creating a new company with name {companyDto.Name}",
                    statusCode: StatusCodes.Status500InternalServerError);
            }
        }

        // DELETE: api/Companies/5
        [HttpDelete("{id}"), Authorize(Roles = "Admin")]
        public async Task<IActionResult> DeleteCompany(Guid id)
        {
            _logger.LogInformation($"{nameof(CompaniesController)} Deleting company with id {id}");
            await _cache.RemoveAsync("companies");
            await _cache.RemoveAsync("companyNames");
            await _cache.RemoveAsync($"company:{id}");
            var (isSuccess, message) = await _companyService.DeleteCompanyAsync(id);
            if (isSuccess)
            {
                return Ok(message);
            }
            return BadRequest(message);
        }

        [HttpGet, Route("get-location-autosuggestion")]
        [ProducesResponseType(typeof(string[]), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetAutoSuggestion(string search)
        {
            return Ok(await _companyService.GetAutoSuggestion(search));
        }

        [HttpGet, Route("GetMapFromLatLong")]
        [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetMapFromLatLong(decimal lat, decimal lon, int zoomLevel = 15, int width = 2048, int height = 200)
        {
            var cacheKey = $"company-map-{lat}-{lon}-{zoomLevel}";
            var image = await _cache.GetOrSetAsync(cacheKey,
            async () =>
            {
                return await _companyService.GetMapFromLatLong(lat, lon, zoomLevel, width, height);
            })!;

            if (image.Length > 0)
            {
                return Ok(image);
            }
            //return BadRequest();
            return Problem(
                type: $"https://httpstatuses.com/400",
                title: "Unable to find a map.",
                detail: $"Error fetching map from lat:{lat} lon{lon}",
                statusCode: StatusCodes.Status400BadRequest);
        }

        [HttpGet, Route("postcode-auto-complete")]
        [ProducesResponseType(typeof(string[]), StatusCodes.Status200OK)]
        public async Task<IActionResult> PostcodeAutoComplete(string postcode)
        {
            var cacheKey = $"postcode:{postcode}";
            var cacheOptions = new DistributedCacheEntryOptions()
                .SetAbsoluteExpiration(TimeSpan.FromMinutes(20))
                .SetSlidingExpiration(TimeSpan.FromMinutes(2));

            var postcodes = await _cache.GetOrSetAsync(cacheKey,
            async () =>
            {
                _logger.LogInformation($"Cache miss. Fetching data for key: {cacheKey} from database.");
                return await _companyService.PostcodeAutoComplete(postcode);
            }, cacheOptions);

            return Ok(postcodes);
        }

        [ProducesResponseType(200)]
        [HttpGet, Route("postcode-lookup")]
        [ProducesResponseType(typeof(PostcodeLookup), StatusCodes.Status200OK)]
        public async Task<IActionResult> PostcodeLookup(string postcode)
        {
            var cacheKey = $"{postcode}";
            var cacheOptions = new DistributedCacheEntryOptions()
                .SetAbsoluteExpiration(TimeSpan.FromMinutes(20))
                .SetSlidingExpiration(TimeSpan.FromMinutes(2));

            var postcodeData = await _cache.GetOrSetAsync(cacheKey,
            async () =>
            {
                _logger.LogInformation($"Cache miss. Fetching data for key: {cacheKey} from database.");
                return await _companyService.PostCodeLookup(postcode);
            }, cacheOptions);

            
            return Ok(postcodeData);
        }

        [HttpGet, Route("GetCompanyEmployeeCountByMonth")]
        [ProducesResponseType(typeof(List<CompanyEmployeeCount>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetCompanyEmployeeCountByMonth(Guid companyId)
        {
            if (!await _companyAccess.CanAccessCompanyAsync(User, companyId))
            {
                return Forbid();
            }

            var result = await _cache.GetOrSetAsync($"employee_count_{companyId}",
            async () =>
            {
                return await _companyService.GetCompanyEmployeeCountByMonth(companyId);
            })!;

            if (result != null)
            {
                return Ok(result);
            }
            //return BadRequest();
            return Problem(
               type: $"https://httpstatuses.com/400",
               title: "Unable to calculate employee counts",
               detail: $"Error fetching employee counts",
               statusCode: StatusCodes.Status400BadRequest);
        }
    }
}