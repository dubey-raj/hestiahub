using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Http;
using SmartSociety.Application.Documents;
using SmartSociety.Application.Residents;
using SmartSociety.Domain.Residents;
using SmartSocietynet48.Api.Auditing;

namespace SmartSocietynet48.Api.Controllers
{
    [RoutePrefix("api/v1/societies/{societyId:guid}")]
    public sealed class ResidentController : CompatibilityController
    {
        [HttpGet]
        [Route("residents")]
        [Authorize]
        public async Task<HttpResponseMessage> Residents(
            Guid societyId, int page = 1, int pageSize = 20,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            var roles = await ReadRolesAsync(
                societyId, "Resident", societyId, cancellationToken);
            if (roles == null)
                return NotFoundWithAudit(
                    "Read", "Resident", societyId, societyId);
            var result = await Services.Residents.ListAsync(
                Actor, societyId, roles, page, pageSize, cancellationToken);
            AuditAllowed("Read", "Resident", societyId, societyId);
            return Request.CreateResponse(HttpStatusCode.OK, result);
        }

        [HttpPost]
        [Route("residents")]
        [Authorize]
        public async Task<HttpResponseMessage> CreateResident(
            Guid societyId, ResidentRequest request,
            CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "Resident", "Create", societyId,
                    cancellationToken))
                return NotFoundWithAudit(
                    "Create", "Resident", societyId, societyId);
            var result = await Services.Residents.CreateAsync(
                Actor, RequestAudit.TraceId(Request), societyId,
                request.FullName, request.Email, request.Phone,
                request.EmergencyContact, request.UserId,
                ParseStatus(request.Status), cancellationToken);
            return Created("/api/v1/societies/" + societyId + "/residents", result);
        }

        [HttpGet]
        [Route("residents/{residentId:guid}")]
        [Authorize]
        public async Task<HttpResponseMessage> Resident(
            Guid societyId, Guid residentId, CancellationToken cancellationToken)
        {
            var roles = await ReadRolesAsync(
                societyId, "Resident", residentId, cancellationToken);
            if (roles == null)
                return NotFoundWithAudit(
                    "Read", "Resident", societyId, residentId);
            var result = await Services.Residents.GetAsync(
                Actor, societyId, residentId, roles, cancellationToken);
            if (result == null)
                return NotFoundWithAudit(
                    "Read", "Resident", societyId, residentId);
            AuditAllowed("Read", "Resident", societyId, residentId);
            return Request.CreateResponse(HttpStatusCode.OK, result);
        }

        [HttpPatch]
        [Route("residents/{residentId:guid}")]
        [Authorize]
        public async Task<HttpResponseMessage> UpdateResident(
            Guid societyId, Guid residentId, ResidentRequest request,
            CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "Resident", "Update", residentId,
                    cancellationToken))
                return NotFoundWithAudit(
                    "Update", "Resident", societyId, residentId);
            var result = await Services.Residents.UpdateAsync(
                Actor, RequestAudit.TraceId(Request), societyId, residentId,
                request.FullName, request.Email, request.Phone,
                request.EmergencyContact, request.UserId,
                ParseStatus(request.Status), cancellationToken);
            if (result == null)
                return NotFoundWithAudit(
                    "Update", "Resident", societyId, residentId);
            return Request.CreateResponse(HttpStatusCode.OK, result);
        }

        [HttpGet]
        [Route("residents/{residentId:guid}/family")]
        [Authorize]
        public async Task<HttpResponseMessage> Family(
            Guid societyId, Guid residentId, CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "FamilyMember", "Read", residentId,
                    cancellationToken))
                return NotFoundWithAudit(
                    "Read", "FamilyMember", societyId, residentId);
            var result = await Services.Residents.ListFamilyAsync(
                societyId, residentId, cancellationToken);
            AuditAllowed("Read", "FamilyMember", societyId, residentId);
            return Request.CreateResponse(HttpStatusCode.OK, result);
        }

        [HttpPost]
        [Route("residents/{residentId:guid}/family")]
        [Authorize]
        public async Task<HttpResponseMessage> AddFamily(
            Guid societyId, Guid residentId, FamilyRequest request,
            CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "FamilyMember", "Create", residentId,
                    cancellationToken))
                return NotFoundWithAudit(
                    "Create", "FamilyMember", societyId, residentId);
            var result = await Services.Residents.AddFamilyAsync(
                Actor, RequestAudit.TraceId(Request), societyId, residentId,
                request.Name, request.Relationship, cancellationToken);
            return Created(
                "/api/v1/societies/" + societyId + "/residents/" +
                residentId + "/family", result);
        }

        [HttpGet]
        [Route("flats/{flatId:guid}/ownerships")]
        [Authorize]
        public async Task<HttpResponseMessage> Ownerships(
            Guid societyId, Guid flatId, CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "Ownership", "Read", flatId, cancellationToken))
                return NotFoundWithAudit(
                    "Read", "Ownership", societyId, flatId);
            var result = await ((SmartSociety.Application.Residents.IResidentService)
                Services.Residents).ListOwnershipsAsync(
                    societyId, flatId, cancellationToken);
            AuditAllowed("Read", "Ownership", societyId, flatId);
            return Request.CreateResponse(HttpStatusCode.OK, result);
        }

        [HttpPost]
        [Route("flats/{flatId:guid}/ownerships")]
        [Authorize]
        public async Task<HttpResponseMessage> AddOwnership(
            Guid societyId, Guid flatId, OwnershipRequest request,
            CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "Ownership", "Create", flatId, cancellationToken))
                return NotFoundWithAudit(
                    "Create", "Ownership", societyId, flatId);
            var result = await Services.Residents.AddOwnershipAsync(
                Actor, RequestAudit.TraceId(Request), societyId, flatId,
                request.ResidentId, request.EffectiveFrom,
                request.EffectiveUntil, cancellationToken);
            return Created(
                "/api/v1/societies/" + societyId + "/flats/" + flatId +
                "/ownerships", result);
        }

        [HttpGet]
        [Route("flats/{flatId:guid}/occupancies")]
        [Authorize]
        public async Task<HttpResponseMessage> Occupancies(
            Guid societyId, Guid flatId, CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "Occupancy", "Read", flatId, cancellationToken))
                return NotFoundWithAudit(
                    "Read", "Occupancy", societyId, flatId);
            var result = await ((SmartSociety.Application.Residents.IResidentService)
                Services.Residents).ListOccupanciesAsync(
                    societyId, flatId, cancellationToken);
            AuditAllowed("Read", "Occupancy", societyId, flatId);
            return Request.CreateResponse(HttpStatusCode.OK, result);
        }

        [HttpPost]
        [Route("flats/{flatId:guid}/occupancies")]
        [Authorize]
        public async Task<HttpResponseMessage> AddOccupancy(
            Guid societyId, Guid flatId, OccupancyRequest request,
            CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "Occupancy", "Create", flatId, cancellationToken))
                return NotFoundWithAudit(
                    "Create", "Occupancy", societyId, flatId);
            var result = await Services.Residents.AddOccupancyAsync(
                Actor, RequestAudit.TraceId(Request), societyId, flatId,
                request.ResidentId, request.OccupantType, request.MoveInDate,
                request.MoveOutDate, cancellationToken);
            return Created(
                "/api/v1/societies/" + societyId + "/flats/" + flatId +
                "/occupancies", result);
        }

        [HttpPost]
        [Route("flats/{flatId:guid}/primary-resident")]
        [Authorize]
        public async Task<HttpResponseMessage> AssignPrimaryResident(
            Guid societyId, Guid flatId, PrimaryResidentRequest request,
            CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "HouseholdAssignment", "Create", flatId,
                    cancellationToken))
                return NotFoundWithAudit(
                    "Create", "HouseholdAssignment", societyId, flatId);
            var result = await Services.Residents.AssignPrimaryAsync(
                Actor, RequestAudit.TraceId(Request), societyId, flatId, request,
                cancellationToken);
            return Created(
                "/api/v1/societies/" + societyId + "/flats/" + flatId +
                "/household", result);
        }

        [HttpGet]
        [Route("flats/{flatId:guid}/household")]
        [Authorize]
        public async Task<HttpResponseMessage> Household(
            Guid societyId, Guid flatId, CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "HouseholdMember", "Read", flatId,
                    cancellationToken))
                return NotFoundWithAudit(
                    "Read", "HouseholdMember", societyId, flatId);
            var result = await Services.Residents.GetHouseholdAsync(
                societyId, flatId, cancellationToken);
            AuditAllowed("Read", "HouseholdMember", societyId, flatId);
            return Request.CreateResponse(HttpStatusCode.OK, result);
        }

        [HttpPost]
        [Route("flats/{flatId:guid}/household/members")]
        [Authorize]
        public async Task<HttpResponseMessage> AddHouseholdMember(
            Guid societyId, Guid flatId, HouseholdMemberRequest request,
            CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "HouseholdMember", "Create", flatId,
                    cancellationToken))
                return NotFoundWithAudit(
                    "Create", "HouseholdMember", societyId, flatId);
            var result = await Services.Residents.AddHouseholdMemberAsync(
                Actor, RequestAudit.TraceId(Request), societyId, flatId, request,
                cancellationToken);
            return Created(
                "/api/v1/societies/" + societyId + "/flats/" + flatId +
                "/household/members", result);
        }

        [HttpPatch]
        [Route("flats/{flatId:guid}/household/members/{memberId:guid}")]
        [Authorize]
        public async Task<HttpResponseMessage> UpdateHouseholdMember(
            Guid societyId, Guid flatId, Guid memberId,
            HouseholdMemberRequest request, CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "HouseholdMember", "Update", flatId,
                    cancellationToken))
                return NotFoundWithAudit(
                    "Update", "HouseholdMember", societyId, memberId);
            var result = await Services.Residents.UpdateHouseholdMemberAsync(
                Actor, RequestAudit.TraceId(Request), societyId, flatId, memberId,
                request, cancellationToken);
            if (result == null)
                return NotFoundWithAudit(
                    "Update", "HouseholdMember", societyId, memberId);
            return Request.CreateResponse(HttpStatusCode.OK, result);
        }

        [HttpDelete]
        [Route("flats/{flatId:guid}/household/members/{memberId:guid}")]
        [Authorize]
        public async Task<HttpResponseMessage> RemoveHouseholdMember(
            Guid societyId, Guid flatId, Guid memberId,
            CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "HouseholdMember", "Delete", flatId,
                    cancellationToken))
                return NotFoundWithAudit(
                    "Delete", "HouseholdMember", societyId, memberId);
            if (!await Services.Residents.RemoveHouseholdMemberAsync(
                    Actor, RequestAudit.TraceId(Request), societyId, flatId,
                    memberId, cancellationToken))
                return NotFoundWithAudit(
                    "Delete", "HouseholdMember", societyId, memberId);
            return new HttpResponseMessage(HttpStatusCode.NoContent)
            {
                RequestMessage = Request
            };
        }

        [HttpPost]
        [Route("tenant-requests")]
        [Authorize]
        public async Task<HttpResponseMessage> SubmitTenantRequest(
            Guid societyId, TenantApprovalSubmission request,
            CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "TenantApprovalRequest", "Create", societyId,
                    cancellationToken))
                return NotFoundWithAudit(
                    "Create", "TenantApprovalRequest", societyId, societyId);
            var result = await Services.Residents.SubmitTenantAsync(
                Actor, RequestAudit.TraceId(Request), societyId, request,
                cancellationToken);
            return Created(
                "/api/v1/societies/" + societyId + "/tenant-requests", result);
        }

        [HttpPost]
        [Route("tenant-requests/bulk")]
        [Authorize]
        public async Task<HttpResponseMessage> SubmitTenantRequests(
            Guid societyId, TenantBulkSubmission request,
            CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "TenantApprovalRequest", "Create", societyId,
                    cancellationToken))
                return NotFoundWithAudit(
                    "Create", "TenantApprovalRequest", societyId, societyId);
            var result = await Services.Residents.SubmitTenantBulkAsync(
                Actor, RequestAudit.TraceId(Request), societyId, request,
                cancellationToken);
            return Request.CreateResponse(HttpStatusCode.OK, result);
        }

        [HttpGet]
        [Route("tenant-requests/pending")]
        [Authorize]
        public async Task<HttpResponseMessage> PendingTenantRequests(
            Guid societyId, CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "TenantApprovalRequest", "Read", societyId,
                    cancellationToken))
                return NotFoundWithAudit(
                    "Read", "TenantApprovalRequest", societyId, societyId);
            var result = await Services.Residents.ListPendingAsync(
                societyId, cancellationToken);
            AuditAllowed("Read", "TenantApprovalRequest", societyId, societyId);
            return Request.CreateResponse(HttpStatusCode.OK, result);
        }

        [HttpPost]
        [Route("tenant-requests/{requestId:guid}/decision")]
        [Authorize]
        public async Task<HttpResponseMessage> DecideTenantRequest(
            Guid societyId, Guid requestId, TenantApprovalDecision request,
            CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "TenantApprovalRequest", "Decide", requestId,
                    cancellationToken))
                return NotFoundWithAudit(
                    "Decide", "TenantApprovalRequest", societyId, requestId);
            var result = await Services.Residents.DecideAsync(
                Actor, RequestAudit.TraceId(Request), societyId, requestId,
                request, cancellationToken);
            if (result == null)
                return NotFoundWithAudit(
                    "Decide", "TenantApprovalRequest", societyId, requestId);
            return Request.CreateResponse(HttpStatusCode.OK, result);
        }

        [HttpGet]
        [Route("flat-relationships")]
        [Authorize]
        public async Task<HttpResponseMessage> FlatRelationships(
            Guid societyId, CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "Ownership", "Read", societyId,
                    cancellationToken))
                return NotFoundWithAudit(
                    "Read", "Ownership", societyId, societyId);
            var result = await Services.Residents.GetFlatRelationshipsAsync(
                societyId, cancellationToken);
            AuditAllowed("Read", "Ownership", societyId, societyId);
            return Request.CreateResponse(HttpStatusCode.OK, result);
        }

        [HttpGet]
        [Route("directory-visibility")]
        [Authorize]
        public async Task<HttpResponseMessage> DirectoryVisibility(
            Guid societyId, CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "DirectoryVisibility", "Read", societyId,
                    cancellationToken))
                return NotFoundWithAudit(
                    "Read", "DirectoryVisibility", societyId, societyId);
            var result = await Services.Residents.ListDirectoryRulesAsync(
                societyId, cancellationToken);
            AuditAllowed("Read", "DirectoryVisibility", societyId, societyId);
            return Request.CreateResponse(HttpStatusCode.OK, result);
        }

        [HttpPut]
        [Route("directory-visibility")]
        [Authorize]
        public async Task<HttpResponseMessage> ReplaceDirectoryVisibility(
            Guid societyId, DirectoryRulesRequest request,
            CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "DirectoryVisibility", "Update", societyId,
                    cancellationToken))
                return NotFoundWithAudit(
                    "Update", "DirectoryVisibility", societyId, societyId);
            await Services.Residents.ReplaceDirectoryRulesAsync(
                Actor, RequestAudit.TraceId(Request), societyId,
                request.Items, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.NoContent)
            {
                RequestMessage = Request
            };
        }

        [HttpPost]
        [Route("documents")]
        [Authorize]
        public async Task<HttpResponseMessage> UploadDocument(
            Guid societyId, CancellationToken cancellationToken)
        {
            if (!Request.Content.IsMimeMultipartContent())
                return Invalid("A multipart form is required.");
            var provider = await Request.Content.ReadAsMultipartAsync(
                new MultipartMemoryStreamProvider(), cancellationToken);
            var file = provider.Contents.FirstOrDefault(item =>
                item.Headers.ContentDisposition != null &&
                string.Equals(
                    item.Headers.ContentDisposition.Name.Trim('"'), "file",
                    StringComparison.OrdinalIgnoreCase));
            var ownerType = await FormValueAsync(provider, "ownerType");
            var ownerText = await FormValueAsync(provider, "ownerId");
            Guid ownerId;
            if (file == null || ownerType != "Resident" ||
                !Guid.TryParse(ownerText, out ownerId))
                return Invalid("A resident owner and file are required.");
            var bytes = await file.ReadAsByteArrayAsync();
            var length = bytes.LongLength;
            if (length <= 0 || length > DocumentWorkflows.MaximumSize)
                return Invalid("The file must be no larger than 5 MB.");
            var fileName = file.Headers.ContentDisposition.FileName.Trim('"');
            var mediaType = file.Headers.ContentType != null
                ? file.Headers.ContentType.MediaType
                : string.Empty;
            if (!await IsAuthorizedAsync(
                    societyId, "Document", "Create", ownerId,
                    cancellationToken))
                return NotFoundWithAudit(
                    "Upload", "Document", societyId, ownerId);
            using (var stream = new MemoryStream(bytes, false))
            {
                var result = await ((IDocumentStore)Services.Documents).StoreAsync(
                    Actor, RequestAudit.TraceId(Request), societyId, ownerType,
                    ownerId, fileName, mediaType, length, stream,
                    cancellationToken);
                return Created(
                    "/api/v1/societies/" + societyId + "/documents/" + result.Id,
                    result);
            }
        }

        [HttpGet]
        [Route("documents/{documentId:guid}")]
        [Authorize]
        public async Task<HttpResponseMessage> DownloadDocument(
            Guid societyId, Guid documentId, CancellationToken cancellationToken)
        {
            if (!await IsAuthorizedAsync(
                    societyId, "Document", "Read", documentId,
                    cancellationToken))
                return NotFoundWithAudit(
                    "Read", "Document", societyId, documentId);
            var document = await ((IDocumentStore)Services.Documents).OpenAsync(
                societyId, documentId, cancellationToken);
            if (document == null)
                return NotFoundWithAudit(
                    "Read", "Document", societyId, documentId);
            AuditAllowed("Read", "Document", societyId, documentId);
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                RequestMessage = Request,
                Content = new StreamContent(document.Content)
            };
            response.Content.Headers.ContentType =
                new MediaTypeHeaderValue(document.MediaType);
            response.Content.Headers.ContentLength = document.Size;
            response.Content.Headers.ContentDisposition =
                new ContentDispositionHeaderValue("attachment")
                {
                    FileName = "\"" +
                        document.FileName.Replace("\"", string.Empty) + "\""
                };
            response.Headers.TryAddWithoutValidation(
                "Cache-Control", "private, no-store");
            return response;
        }

        private async Task<IReadOnlyList<string>> ReadRolesAsync(
            Guid societyId, string resource, Guid resourceId,
            CancellationToken cancellationToken)
        {
            var request = new SmartSociety.Application.Security.SocietyAuthorizationRequest(
                Actor, societyId, resource, "Read", resourceId);
            if (!await Services.Authorization.IsAllowedAsync(
                    request, cancellationToken))
                return null;
            return await Services.Access.GetGrantedRolesAsync(
                request, cancellationToken);
        }

        private static ResidentStatus? ParseStatus(string status)
        {
            if (string.IsNullOrWhiteSpace(status))
                return null;
            ResidentStatus value;
            if (Enum.TryParse(status.Trim(), true, out value) &&
                Enum.IsDefined(typeof(ResidentStatus), value))
                return value;
            throw new ResidentValidationException("The resident status is invalid.");
        }

        private static async Task<string> FormValueAsync(
            MultipartMemoryStreamProvider provider, string name)
        {
            var content = provider.Contents.FirstOrDefault(item =>
                item.Headers.ContentDisposition != null &&
                string.Equals(
                    item.Headers.ContentDisposition.Name.Trim('"'), name,
                    StringComparison.OrdinalIgnoreCase));
            return content == null ? null :
                (await content.ReadAsStringAsync()).Trim();
        }
    }

    public sealed class ResidentRequest
    {
        public string FullName { get; set; }
        public string Email { get; set; }
        public string Phone { get; set; }
        public string EmergencyContact { get; set; }
        public string UserId { get; set; }
        public string Status { get; set; }
    }

    public sealed class FamilyRequest
    {
        public string Name { get; set; }
        public string Relationship { get; set; }
    }

    public sealed class OwnershipRequest
    {
        public Guid ResidentId { get; set; }
        public CivilDate EffectiveFrom { get; set; }
        public CivilDate? EffectiveUntil { get; set; }
    }

    public sealed class OccupancyRequest
    {
        public Guid ResidentId { get; set; }
        public string OccupantType { get; set; }
        public CivilDate MoveInDate { get; set; }
        public CivilDate? MoveOutDate { get; set; }
    }

    public sealed class DirectoryRulesRequest
    {
        public IReadOnlyList<DirectoryRule> Items { get; set; }
    }
}
