using Microsoft.AspNetCore.Mvc;
using SankalpAPI.Model;
using SankalpAPI.Services;

namespace SankalpAPI.Controllers
{
    /// <summary>
    /// Admin group management. Unlike public portal endpoints, these routes require
    /// the X-Client-Token checked by ClientTokenMiddleware.
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Produces("application/json")]
    [Consumes("application/json")]
    public class GroupController : ControllerBase
    {
        private readonly GroupService _groupService;
        private readonly AdminHierarchyService _hierarchy;

        public GroupController(GroupService groupService, AdminHierarchyService hierarchy)
        {
            _groupService = groupService;
            _hierarchy = hierarchy;
        }

        [HttpGet("List")]
        [ProducesResponseType(typeof(GroupManagementResponse<GroupManagementListDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(GroupManagementResponse<GroupManagementListDto>), StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> List()
        {
            var scopes = _hierarchy.GetScopes((string)HttpContext.Items["UserID"]!);
            if (scopes.Count == 0)
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "The authenticated user has no active administrator scope." });
            var result = await _groupService.GetGroupManagementAsync();
            if (result.Data != null && !scopes.Any(s => s.Role == "SUPER_ADMIN"))
            {
                result.Data.Groups = result.Data.Groups.Where(g => scopes.Any(s => s.PortalId == g.PortalId)).ToList();
                result.Data.SubGroups = result.Data.SubGroups.Where(g => scopes.Any(s => s.PortalId == g.PortalId && (s.Role == "GROUP_ADMIN" || s.SubgroupId == g.Id))).ToList();
            }
            return result.Status ? Ok(result) : StatusCode(StatusCodes.Status500InternalServerError, result);
        }

        [HttpPost("Create")]
        [ProducesResponseType(typeof(GroupManagementResponse<GroupDto>), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(GroupManagementResponse<GroupDto>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Create([FromBody] CreateGroupRequest request)
        {
            if (!_hierarchy.GetScopes((string)HttpContext.Items["UserID"]!).Any(s => s.Role == "SUPER_ADMIN")) return StatusCode(403);
            if (request == null || !ModelState.IsValid)
            {
                return BadRequest(new GroupManagementResponse<GroupDto>
                {
                    Status = false,
                    Message = "Please provide valid group details."
                });
            }

            var result = await _groupService.CreateGroupAsync(request);
            return result.Status
                ? StatusCode(StatusCodes.Status201Created, result)
                : BadRequest(result);
        }

        [HttpPost("CreateSubGroup")]
        [ProducesResponseType(typeof(GroupManagementResponse<SubGroupDto>), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(GroupManagementResponse<SubGroupDto>), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> CreateSubGroup([FromBody] CreateSubGroupRequest request)
        {
            if (request == null || !ModelState.IsValid)
            {
                return BadRequest(new GroupManagementResponse<SubGroupDto>
                {
                    Status = false,
                    Message = "Please provide valid subgroup details."
                });
            }

            if (!_hierarchy.GetScopes((string)HttpContext.Items["UserID"]!).Any(s => s.Role == "SUPER_ADMIN" || (s.Role == "GROUP_ADMIN" && s.PortalId == request.PortalId))) return StatusCode(403);

            var result = await _groupService.CreateSubGroupAsync(request);
            return result.Status
                ? StatusCode(StatusCodes.Status201Created, result)
                : BadRequest(result);
        }
    }
}
