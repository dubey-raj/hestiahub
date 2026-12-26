using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Http;
using SmartSociety.Application.Societies;
using SmartSociety.Domain.Societies;
using SmartSocietynet48.Api.Auditing;
using SmartSocietynet48.Infrastructure.Societies;

namespace SmartSocietynet48.Api.Controllers
{
    [RoutePrefix("api/v1/societies")]
    public sealed class SocietyController : CompatibilityController
    {
        [HttpGet]
        [Route("~/api/v1/platform/dashboard")]
        [Authorize]
        public async Task<HttpResponseMessage> PlatformDashboard(
            CancellationToken cancellationToken)
        {
            if (!await Services.Identity.IsPlatformAdministratorAsync(
                    Actor, cancellationToken))
                return NotFoundWithAudit("Read", "PlatformDashboard");
            var response = Request.CreateResponse(HttpStatusCode.OK, new
            {
                totalSocieties = await Services.Database.ExecuteScalarAsync<int>(
                    @"SELECT COUNT(*) FROM ""Societies""", null,
                    cancellationToken),
                totalUsers = await Services.Database.ExecuteScalarAsync<int>(
                    @"SELECT COUNT(*) FROM ""AspNetUsers""", null,
                    cancellationToken)
            });
            AuditAllowed("Read", "PlatformDashboard");
            return response;
        }

        [HttpGet]
        [Route("~/api/v1/me/societies")]
        [Authorize]
        public async Task<HttpResponseMessage> MySocieties(
            int page = 1, int pageSize = 20,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            try
            {
                var result = await Services.Access.GetSocietiesAsync(
                    Actor, page, pageSize, cancellationToken);
                AuditAllowed("List", "SocietyMembership");
                return Request.CreateResponse(HttpStatusCode.OK, result);
            }
            catch (SocietyValidationException exception)
            {
                return Invalid(exception.Message);
            }
        }

        [HttpGet]
        [Route("")]
        [Authorize]
        public async Task<HttpResponseMessage> List(
            int page = 1, int pageSize = 20,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            if (!await IsPlatformAdminAsync(cancellationToken))
                return NotFoundWithAudit("List", "Society");
            var result = await Services.Societies.ListRegisteredAsync(
                page, pageSize, cancellationToken);
            AuditAllowed("List", "Society");
            return Request.CreateResponse(HttpStatusCode.OK, result);
        }

        [HttpPost]
        [Route("")]
        [Authorize]
        public async Task<HttpResponseMessage> Register(
            SocietyRegistration request, CancellationToken cancellationToken)
        {
            if (!await IsPlatformAdminAsync(cancellationToken))
                return NotFoundWithAudit("Register", "Society");
            var created = await Services.Societies.RegisterAsync(
                Actor, request, cancellationToken);
            return Created("/api/v1/societies/" + created.Id.ToString("D"), created);
        }

        [HttpGet]
        [Route("{societyId:guid}")]
        [Authorize]
        public async Task<HttpResponseMessage> Profile(
            Guid societyId, CancellationToken cancellationToken)
        {
            if (!await CanReadProfileAsync(societyId, cancellationToken))
                return NotFoundWithAudit(
                    "Read", "SocietyProfile", societyId, societyId);
            var result = await Services.Societies.FindAsync(
                societyId, cancellationToken);
            if (result == null)
                return NotFoundWithAudit(
                    "Read", "SocietyProfile", societyId, societyId);
            AuditAllowed("Read", "SocietyProfile", societyId, societyId);
            return Request.CreateResponse(HttpStatusCode.OK, new
            {
                result.Id,
                result.Name,
                result.Address,
                result.FinancialYearDefinition,
                result.Status
            });
        }

        [HttpPatch]
        [Route("{societyId:guid}")]
        [Authorize]
        public async Task<HttpResponseMessage> UpdateProfile(
            Guid societyId, SocietyProfileUpdate request,
            CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "SocietyProfile", "Update", societyId,
                    cancellationToken) &&
                !await IsPlatformAdminAsync(cancellationToken))
                return NotFoundWithAudit(
                    "Update", "SocietyProfile", societyId, societyId);
            if (request == null)
                return Invalid("Invalid society profile.");
            var existing = await Services.Societies.FindAsync(
                societyId, cancellationToken);
            if (existing == null)
                return NotFoundWithAudit(
                    "Update", "SocietyProfile", societyId, societyId);
            await Services.Societies.UpdateProfileAsync(
                Actor, RequestAudit.TraceId(Request), societyId,
                new SocietyStore.SocietyProfileInput
                {
                    Name = request.Name,
                    Address = request.Address,
                    FinancialYearDefinition = request.FinancialYearDefinition
                }, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.NoContent)
            {
                RequestMessage = Request
            };
        }

        [HttpPost]
        [Route("{societyId:guid}/initial-administrator")]
        [Authorize]
        public async Task<HttpResponseMessage> InitialAdministrator(
            Guid societyId, InitialAdministratorRequest request,
            CancellationToken cancellationToken)
        {
            if (!await IsPlatformAdminAsync(cancellationToken))
                return NotFoundWithAudit(
                    "Create", "InitialSocietyAdministrator", societyId,
                    societyId);
            var created = await Services.Societies.CreateInitialAdministratorAsync(
                Actor, RequestAudit.TraceId(Request), societyId,
                request.Email, request.Password, cancellationToken);
            return Created(
                "/api/v1/societies/" + societyId + "/memberships/" +
                created.MembershipId, created);
        }

        [HttpPost]
        [Route("{societyId:guid}/users")]
        [Authorize]
        public async Task<HttpResponseMessage> CreateUser(
            Guid societyId, CreateSocietyUserRequest request,
            CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "SocietyMembership", "Create", societyId,
                    cancellationToken))
                return NotFoundWithAudit(
                    "Create", "SocietyMembership", societyId, societyId);
            var created = await Services.Societies.CreateUserAsync(
                Actor, RequestAudit.TraceId(Request), societyId,
                new SocietyUserCreation(
                    request.Username, request.Email, request.Role,
                    request.EffectiveFrom, request.EffectiveUntil),
                cancellationToken);
            return Created(
                "/api/v1/societies/" + societyId + "/memberships/" +
                created.MembershipId, created);
        }

        [HttpGet]
        [Route("{societyId:guid}/users/options")]
        [Authorize]
        public async Task<HttpResponseMessage> UserOptions(
            Guid societyId, int page = 1, int pageSize = 100, string role = null,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            if (!await IsAuthorizedAsync(
                    societyId, "SocietyMembership", "Create", societyId,
                    cancellationToken))
                return NotFoundWithAudit(
                    "List", "SocietyMembership", societyId, societyId);
            var items = await Services.Societies.ListUserOptionsAsync(
                societyId, Actor, role, page, pageSize, cancellationToken);
            var total = await Services.Societies.CountUserOptionsAsync(
                societyId, Actor, role, cancellationToken);
            AuditAllowed("List", "SocietyMembership", societyId, societyId);
            return Request.CreateResponse(HttpStatusCode.OK, new
            {
                items,
                page,
                pageSize,
                total
            });
        }

        [HttpGet]
        [Route("{societyId:guid}/my-flats")]
        [Authorize]
        public async Task<HttpResponseMessage> MyFlats(
            Guid societyId, CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "MyFlat", "Read", societyId,
                    cancellationToken))
                return NotFoundWithAudit("Read", "MyFlat", societyId, societyId);
            var today = Services.Clock.IndiaToday();
            var items = await Services.Database.QueryAsync<MyFlatRow>(
                @"SELECT DISTINCT f.""Id"", f.""Identifier"", f.""Type"", f.""Area"",
                         f.""OccupancyStatus"", h.""EffectiveFrom"" AS ""OwnershipFrom"",
                         h.""EffectiveUntil"" AS ""OwnershipUntil""
                  FROM ""HouseholdAssignments"" h
                  JOIN ""Flats"" f ON f.""Id"" = h.""FlatId""
                    AND f.""SocietyId"" = h.""SocietyId""
                  WHERE h.""SocietyId"" = @SocietyId AND h.""AccountId"" = @UserId
                    AND h.""EffectiveFrom"" <= @Today
                    AND (h.""EffectiveUntil"" IS NULL OR h.""EffectiveUntil"" >= @Today)
                  ORDER BY f.""Identifier"", f.""Id""",
                new { SocietyId = societyId, UserId = Actor, Today = today },
                cancellationToken);
            AuditAllowed("Read", "MyFlat", societyId, societyId);
            return Request.CreateResponse(HttpStatusCode.OK, new
            {
                items,
                page = 1,
                pageSize = items.Count,
                total = items.Count
            });
        }

        [HttpGet]
        [Route("{societyId:guid}/buildings")]
        [Authorize]
        public Task<HttpResponseMessage> Buildings(
            Guid societyId, int page = 1, int pageSize = 20,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            return ReadAsync(
                societyId, "Building", societyId,
                () => Services.Societies.ListBuildingsAsync(
                    societyId, page, pageSize, cancellationToken),
                cancellationToken);
        }

        [HttpPost]
        [Route("{societyId:guid}/buildings")]
        [Authorize]
        public Task<HttpResponseMessage> CreateBuilding(
            Guid societyId, NameRequest request,
            CancellationToken cancellationToken)
        {
            return CreateResourceAsync(
                societyId, "Building", societyId,
                async () => await Services.Societies.CreateBuildingAsync(
                    Actor, RequestAudit.TraceId(Request), societyId,
                    request.Name, cancellationToken),
                "/api/v1/societies/" + societyId + "/buildings",
                cancellationToken);
        }

        [HttpGet]
        [Route("{societyId:guid}/wings")]
        [Authorize]
        public Task<HttpResponseMessage> Wings(
            Guid societyId, int page = 1, int pageSize = 20,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            return ReadAsync(
                societyId, "Wing", societyId,
                () => Services.Societies.ListWingsAsync(
                    societyId, page, pageSize, cancellationToken),
                cancellationToken);
        }

        [HttpPost]
        [Route("{societyId:guid}/wings")]
        [Authorize]
        public Task<HttpResponseMessage> CreateWing(
            Guid societyId, WingRequest request,
            CancellationToken cancellationToken)
        {
            return CreateResourceAsync(
                societyId, "Wing", societyId,
                async () => await Services.Societies.CreateWingAsync(
                    Actor, RequestAudit.TraceId(Request), societyId,
                    request.BuildingId, request.Name, cancellationToken),
                "/api/v1/societies/" + societyId + "/wings",
                cancellationToken);
        }

        [HttpGet]
        [Route("{societyId:guid}/floors")]
        [Authorize]
        public Task<HttpResponseMessage> Floors(
            Guid societyId, int page = 1, int pageSize = 20,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            return ReadAsync(
                societyId, "Floor", societyId,
                () => Services.Societies.ListFloorsAsync(
                    societyId, page, pageSize, cancellationToken),
                cancellationToken);
        }

        [HttpPost]
        [Route("{societyId:guid}/floors")]
        [Authorize]
        public Task<HttpResponseMessage> CreateFloor(
            Guid societyId, FloorRequest request,
            CancellationToken cancellationToken)
        {
            return CreateResourceAsync(
                societyId, "Floor", societyId,
                async () => await Services.Societies.CreateFloorAsync(
                    Actor, RequestAudit.TraceId(Request), societyId,
                    request.WingId, request.Name, cancellationToken),
                "/api/v1/societies/" + societyId + "/floors",
                cancellationToken);
        }

        [HttpGet]
        [Route("{societyId:guid}/flats")]
        [Authorize]
        public Task<HttpResponseMessage> Flats(
            Guid societyId, int page = 1, int pageSize = 20,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            return ReadAsync(
                societyId, "Flat", societyId,
                () => Services.Societies.ListFlatsAsync(
                    societyId, page, pageSize, cancellationToken),
                cancellationToken);
        }

        [HttpPost]
        [Route("{societyId:guid}/flats")]
        [Authorize]
        public Task<HttpResponseMessage> CreateFlat(
            Guid societyId, FlatRequest request,
            CancellationToken cancellationToken)
        {
            return CreateResourceAsync(
                societyId, "Flat", societyId,
                async () => await Services.Societies.CreateFlatAsync(
                    Actor, RequestAudit.TraceId(Request), societyId,
                    request.FloorId, request.Identifier, request.Type, request.Area,
                    request.ParkingCount, request.UsesSharedParking,
                    request.OccupancyStatus, cancellationToken),
                "/api/v1/societies/" + societyId + "/flats",
                cancellationToken);
        }

        [HttpGet]
        [Route("{societyId:guid}/flats/{flatId:guid}")]
        [Authorize]
        public async Task<HttpResponseMessage> Flat(
            Guid societyId, Guid flatId, CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "Flat", "Read", flatId, cancellationToken))
                return NotFoundWithAudit(
                    "Read", "Flat", societyId, flatId);
            var result = await Services.Societies.GetFlatAsync(
                societyId, flatId, cancellationToken);
            if (result == null)
                return NotFoundWithAudit(
                    "Read", "Flat", societyId, flatId);
            AuditAllowed("Read", "Flat", societyId, flatId);
            return Request.CreateResponse(HttpStatusCode.OK, result);
        }

        [HttpPatch]
        [Route("{societyId:guid}/flats/{flatId:guid}")]
        [Authorize]
        public async Task<HttpResponseMessage> UpdateFlat(
            Guid societyId, Guid flatId, FlatRequest request,
            CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "Flat", "Update", flatId, cancellationToken))
                return NotFoundWithAudit(
                    "Update", "Flat", societyId, flatId);
            var result = await Services.Societies.UpdateFlatAsync(
                Actor, RequestAudit.TraceId(Request), societyId, flatId,
                request.FloorId, request.Identifier, request.Type, request.Area,
                request.ParkingCount, request.UsesSharedParking,
                request.OccupancyStatus, cancellationToken);
            if (result == null)
                return NotFoundWithAudit(
                    "Update", "Flat", societyId, flatId);
            return Request.CreateResponse(HttpStatusCode.OK, result);
        }

        [HttpPatch]
        [Route("{societyId:guid}/flats/{flatId:guid}/status")]
        [Authorize]
        public async Task<HttpResponseMessage> UpdateFlatStatus(
            Guid societyId,
            Guid flatId,
            FlatStatusRequest request,
            CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "Flat", "Update", flatId, cancellationToken))
                return NotFoundWithAudit(
                    "ChangeUnitStatus", "Flat", societyId, flatId);
            var result = await Services.Societies.UpdateFlatStatusAsync(
                Actor,
                RequestAudit.TraceId(Request),
                societyId,
                flatId,
                request.Status,
                request.Reason,
                cancellationToken);
            return Request.CreateResponse(HttpStatusCode.OK, result);
        }

        [HttpGet]
        [Route("{societyId:guid}/memberships")]
        [Authorize]
        public Task<HttpResponseMessage> Memberships(
            Guid societyId, int page = 1, int pageSize = 20,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            return ReadAsync(
                societyId, "SocietyMembership", societyId,
                () => Services.Societies.ListMembershipsAsync(
                    societyId, page, pageSize, cancellationToken),
                cancellationToken);
        }

        [HttpPost]
        [Route("{societyId:guid}/memberships")]
        [Authorize]
        public Task<HttpResponseMessage> AssignMembership(
            Guid societyId, MembershipRequest request,
            CancellationToken cancellationToken)
        {
            return CreateResourceAsync(
                societyId, "SocietyMembership", societyId,
                async () => await Services.Societies.AssignMembershipAsync(
                    Actor, RequestAudit.TraceId(Request), societyId,
                    request.UserId, request.Role, request.EffectiveFrom,
                    request.EffectiveUntil, cancellationToken),
                "/api/v1/societies/" + societyId + "/memberships",
                cancellationToken);
        }

        [HttpPatch]
        [Route("{societyId:guid}/memberships/{membershipId:guid}")]
        [Authorize]
        public async Task<HttpResponseMessage> UpdateMembership(
            Guid societyId,
            Guid membershipId,
            MembershipUpdateRequest request,
            CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId,
                    "SocietyMembership",
                    "Update",
                    membershipId,
                    cancellationToken))
                return NotFoundWithAudit(
                    "Update", "SocietyMembership", societyId, membershipId);
            var result = await Services.Societies.UpdateMembershipAsync(
                Actor,
                RequestAudit.TraceId(Request),
                societyId,
                membershipId,
                request.Role,
                request.EffectiveFrom,
                request.EffectiveUntil,
                cancellationToken);
            AuditAllowed("Update", "SocietyMembership", societyId, membershipId);
            return Request.CreateResponse(HttpStatusCode.OK, result);
        }

        [HttpGet]
        [Route("{societyId:guid}/permissions")]
        [Authorize]
        public Task<HttpResponseMessage> Permissions(
            Guid societyId, int page = 1, int pageSize = 20,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            return ReadAsync(
                societyId, "RolePermission", societyId,
                () => Services.Societies.ListPermissionsAsync(
                    societyId, page, pageSize, cancellationToken),
                cancellationToken);
        }

        [HttpPut]
        [Route("{societyId:guid}/permissions")]
        [Authorize]
        public async Task<HttpResponseMessage> ReplacePermissions(
            Guid societyId, PermissionRequest request,
            CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "RolePermission", "Update", societyId,
                    cancellationToken))
                return NotFoundWithAudit(
                    "Update", "RolePermission", societyId, societyId);
            await Services.Societies.ReplacePermissionsAsync(
                Actor, RequestAudit.TraceId(Request), societyId,
                request.Items, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.NoContent)
            {
                RequestMessage = Request
            };
        }

        private async Task<HttpResponseMessage> ReadAsync<T>(
            Guid societyId, string resource, Guid resourceId,
            Func<Task<T>> operation, CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, resource, "Read", resourceId, cancellationToken))
                return NotFoundWithAudit(
                    "Read", resource, societyId, resourceId);
            var result = await operation();
            AuditAllowed("Read", resource, societyId, resourceId);
            return Request.CreateResponse(HttpStatusCode.OK, result);
        }

        private async Task<HttpResponseMessage> CreateResourceAsync<T>(
            Guid societyId, string resource, Guid resourceId,
            Func<Task<T>> operation, string location,
            CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, resource, "Create", resourceId, cancellationToken))
                return NotFoundWithAudit(
                    "Create", resource, societyId, resourceId);
            var result = await operation();
            return Created(location, result);
        }

        private async Task<bool> CanReadProfileAsync(
            Guid societyId, CancellationToken cancellationToken)
        {
            return await IsPlatformAdminAsync(cancellationToken) ||
                await IsAuthorizedAsync(
                    societyId, "SocietyProfile", "Read", societyId,
                    cancellationToken);
        }

        private Task<bool> IsPlatformAdminAsync(
            CancellationToken cancellationToken)
        {
            return Services.Identity.IsPlatformAdministratorAsync(
                Actor, cancellationToken);
        }

        private sealed class MyFlatRow
        {
            public Guid Id { get; set; }
            public string Identifier { get; set; }
            public string Type { get; set; }
            public decimal Area { get; set; }
            public string OccupancyStatus { get; set; }
            public DateTime? OwnershipFrom { get; set; }
            public DateTime? OwnershipUntil { get; set; }
        }
    }

    public sealed class SocietyProfileUpdate
    {
        public string Name { get; set; }
        public string Address { get; set; }
        public string FinancialYearDefinition { get; set; }
    }

    public sealed class InitialAdministratorRequest
    {
        public string Email { get; set; }
        public string Password { get; set; }
    }

    public sealed class CreateSocietyUserRequest
    {
        public string Username { get; set; }
        public string Email { get; set; }
        public string Role { get; set; }
        public CivilDate EffectiveFrom { get; set; }
        public CivilDate? EffectiveUntil { get; set; }
    }

    public sealed class NameRequest
    {
        public string Name { get; set; }
    }

    public sealed class FlatStatusRequest
    {
        public string Status { get; set; }
        public string Reason { get; set; }
    }

    public sealed class WingRequest
    {
        public Guid BuildingId { get; set; }
        public string Name { get; set; }
    }

    public sealed class FloorRequest
    {
        public Guid WingId { get; set; }
        public string Name { get; set; }
    }

    public sealed class FlatRequest
    {
        public Guid FloorId { get; set; }
        public string Identifier { get; set; }
        public string Type { get; set; }
        public decimal Area { get; set; }
        public int ParkingCount { get; set; }
        public bool UsesSharedParking { get; set; }
        public string OccupancyStatus { get; set; }
    }

    public sealed class MembershipRequest
    {
        public string UserId { get; set; }
        public string Role { get; set; }
        public CivilDate EffectiveFrom { get; set; }
        public CivilDate? EffectiveUntil { get; set; }
    }

    public sealed class MembershipUpdateRequest
    {
        public string Role { get; set; }
        public CivilDate EffectiveFrom { get; set; }
        public CivilDate? EffectiveUntil { get; set; }
    }

    public sealed class PermissionRequest
    {
        public IReadOnlyList<PermissionRecord> Items { get; set; }
    }
}
