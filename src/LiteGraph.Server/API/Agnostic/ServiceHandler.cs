namespace LiteGraph.Server.API.Agnostic
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;
    using System.Net;
    using System.Threading;
    using System.Threading.Tasks;
    using LiteGraph;
    using LiteGraph.Coordination;
    using LiteGraph.Serialization;
    using LiteGraph.Server.Classes;
    using LiteGraph.Server.Services;
    using SyslogLogging;

    internal partial class ServiceHandler
    {
#pragma warning disable CS1998 // Async method lacks 'await' operators and will run synchronously

        #region Internal-Members

        #endregion

        #region Private-Members

        private readonly string _Header = "[ServiceHandler] ";
        static string _Hostname = Dns.GetHostName();
        private Settings _Settings = null;
        private LoggingModule _Logging = null;
        private LiteGraphClient _LiteGraph = null;
        private Serializer _Serializer = null;
        private AuthenticationService _Authentication = null;
        private int _SettingsLockTimeoutMs = 10000;

        #endregion

        #region Constructors-and-Factories

        internal ServiceHandler(
            Settings settings,
            LoggingModule logging,
            LiteGraphClient litegraph,
            Serializer serializer,
            AuthenticationService auth)
        {
            _Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _Logging = logging ?? throw new ArgumentNullException(nameof(logging));
            _LiteGraph = litegraph ?? throw new ArgumentNullException(nameof(litegraph));
            _Serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
            _Authentication = auth ?? throw new ArgumentNullException(nameof(auth));

            _Logging.Debug(_Header + "initialized service handler");
        }

        #endregion

        #region Internal-Methods

        #region Admin-Routes

        internal async Task<ResponseContext> BackupExecute(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.BackupRequest == null) throw new ArgumentNullException(nameof(req.BackupRequest));
            if (!req.Authentication.IsSystemAdmin) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);

            using (Activity activity = Observability?.StartActivity("litegraph.backup", ActivityKind.Internal))
            {
                activity?.SetTag("litegraph.backup.operation", "create");

                try
                {
                    await RecordedBackupOperation("create", async () =>
                    {
                        await _LiteGraph.Admin.Backup(req.BackupRequest.Filename, token).ConfigureAwait(false);
                        return true;
                    }).ConfigureAwait(false);

                    activity?.SetStatus(ActivityStatusCode.Ok);
                }
                catch (Exception e)
                {
                    activity?.SetStatus(ActivityStatusCode.Error, e.Message);
                    throw;
                }
            }

            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> BackupRead(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (String.IsNullOrEmpty(req.BackupFilename)) throw new ArgumentNullException(nameof(req.BackupFilename));
            if (!req.Authentication.IsSystemAdmin) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);

            BackupFile data = await RecordedBackupOperation("read", () => _LiteGraph.Admin.BackupRead(req.BackupFilename, token)).ConfigureAwait(false);
            return new ResponseContext(req, data);
        }

        internal async Task<ResponseContext> BackupExists(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (String.IsNullOrEmpty(req.BackupFilename)) throw new ArgumentNullException(nameof(req.BackupFilename));
            if (!req.Authentication.IsSystemAdmin) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);

            bool exists = await RecordedBackupOperation("exists", () => _LiteGraph.Admin.BackupExists(req.BackupFilename, token)).ConfigureAwait(false);
            if (exists) return new ResponseContext(req);
            else return ResponseContext.FromError(req, ApiErrorEnum.NotFound, null, "The specified backup file was not found.");
        }

        internal async Task<ResponseContext> BackupReadAll(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!req.Authentication.IsSystemAdmin) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);

            List<BackupFile> files = await RecordedBackupOperation("read_all", async () =>
            {
                List<BackupFile> ret = new List<BackupFile>();
                await foreach (BackupFile backup in _LiteGraph.Admin.BackupReadAll(token).WithCancellation(token).ConfigureAwait(false))
                {
                    ret.Add(backup);
                }

                return ret;
            }).ConfigureAwait(false);

            return new ResponseContext(req, EnumerationResultBuilder.FromList(files, req.Skip, req.MaxKeys));
        }

        internal async Task<ResponseContext> BackupEnumerate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!req.Authentication.IsSystemAdmin) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);
            if (req.EnumerationQuery == null) req.EnumerationQuery = new EnumerationRequest();
            EnumerationResult<BackupFile> er = await RecordedBackupOperation("enumerate", () => _LiteGraph.Admin.BackupEnumerate(req.EnumerationQuery, token)).ConfigureAwait(false);
            return new ResponseContext(req, er);
        }

        internal async Task<ResponseContext> BackupDelete(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (String.IsNullOrEmpty(req.BackupFilename)) throw new ArgumentNullException(nameof(req.BackupFilename));
            if (!req.Authentication.IsSystemAdmin) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);

            await RecordedBackupOperation("delete", async () =>
            {
                await _LiteGraph.Admin.DeleteBackup(req.BackupFilename, token).ConfigureAwait(false);
                return true;
            }).ConfigureAwait(false);

            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> FlushDatabase(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!req.Authentication.IsSystemAdmin) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);

            await Task.Run(() => _LiteGraph.Flush(), token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal Task<ResponseContext> SettingsRead(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!req.Authentication.IsSystemAdmin) return Task.FromResult(ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed));

            // Return the settings file, not this process's running settings: every node sharing the file then returns the
            // same answer, and values supplied by environment variables are not echoed back into a later save.
            return Task.FromResult(new ResponseContext(req, SettingsFile.Read()));
        }

        internal async Task<ResponseContext> SettingsUpdate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!req.Authentication.IsSystemAdmin) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);
            if (req.Settings == null) return ResponseContext.FromError(req, ApiErrorEnum.BadRequest, null, "A settings object is required.");

            bool clusterEnabled = Cluster != null && Cluster.Enabled;
            SettingsUpdateResult result = new SettingsUpdateResult();

            try
            {
                Settings written;
                using (ILockHandle settingsLock = await Cluster.LockProvider.AcquireAsync(LockKeys.Settings, LockModeEnum.Write, LockAcquireOptions.WaitUpTo(_SettingsLockTimeoutMs), token).ConfigureAwait(false))
                {
                    // Property setters on Settings already validate ranges and nulls, so an invalid payload failed to
                    // deserialize before reaching here.  Values supplied by environment variables keep their file values.
                    written = await SettingsFile.WriteAsync(req.Settings, token).ConfigureAwait(false);
                }

                result.EnvironmentOverrides.AddRange(SettingsFile.OverriddenPaths);

                // Apply live the settings that the running request pipeline reads on every request.
                if (!SettingsFile.IsOverridden("RequestTimeoutSeconds"))
                {
                    _Settings.RequestTimeoutSeconds = written.RequestTimeoutSeconds;
                    result.AppliedLive.Add("RequestTimeoutSeconds");
                }

                // Everything else is captured by long-lived services at startup and requires a restart to take effect.
                result.RestartRequired.Add("Logging");
                result.RestartRequired.Add("Rest");
                result.RestartRequired.Add("LiteGraph");
                result.RestartRequired.Add("Storage");
                result.RestartRequired.Add("Observability");
                result.RestartRequired.Add("Encryption");
                result.RestartRequired.Add("Caching");
                result.RestartRequired.Add("RequestHistory");
                result.RestartRequired.Add("AuthorizationAudit");
                result.RestartRequired.Add("Cluster");

                if (Registry != null)
                {
                    Registry.SettingsRestartPending = SettingsFile.RestartNeeded();
                    try
                    {
                        result.SettingsVersion = await Registry.SignalSettingsChangedAsync(token).ConfigureAwait(false);
                    }
                    catch (Exception e) when (!(e is OperationCanceledException && token.IsCancellationRequested))
                    {
                        _Logging.Warn(_Header + "settings saved but the change could not be signalled through Redis: " + e.Message);
                    }
                }

                result.Success = true;
                if (!clusterEnabled)
                    result.Message = "Settings saved. Restart the server to apply the settings marked as restart-required.";
                else if (result.SettingsVersion.HasValue)
                    result.Message = "Settings saved for every node; each applies live settings within seconds. Request a cluster restart to apply the settings marked as restart-required; nodes restart one at a time.";
                else
                    result.Message = "Settings saved for every node, but Redis is unreachable, so other nodes will not apply live settings until they restart. Request a cluster restart once Redis is back.";

                _Logging.Info(_Header + "server settings updated by system administrator " + req.Authentication.UserGUID);
                return new ResponseContext(req, result);
            }
            catch (LockNotAcquiredException)
            {
                return ResponseContext.FromError(req, ApiErrorEnum.Conflict, null, "Another settings save is in progress; try again.");
            }
            catch (LockProviderUnavailableException e)
            {
                return ResponseContext.FromError(req, ApiErrorEnum.Unavailable, null, "Settings cannot be saved while the lock service is unreachable: " + e.Message);
            }
            catch (Exception e) when (!(e is OperationCanceledException && token.IsCancellationRequested))
            {
                _Logging.Warn(_Header + "settings update failure:" + Environment.NewLine + e.ToString());
                return ResponseContext.FromError(req, ApiErrorEnum.InternalError, null, e.Message);
            }
        }

        internal Task<ResponseContext> SettingsRestart(RequestContext req, CancellationToken token = default)
        {
            // In cluster mode this requests a rolling restart of every node; on a single node it restarts this server.
            return ClusterRestart(req, token);
        }

        #endregion

        #region Access-Helpers

        private bool IsOwnTenant(RequestContext req)
        {
            return req.TenantGUID.HasValue
                && req.Authentication.TenantGUID.HasValue
                && req.TenantGUID.Value.Equals(req.Authentication.TenantGUID.Value);
        }

        private bool CanManageTenant(RequestContext req)
        {
            // System administrators anywhere; tenant administrators within their own tenant.
            return req.Authentication.IsSystemAdmin || (req.Authentication.IsTenantAdmin && IsOwnTenant(req));
        }

        private bool CanManageAccounts(RequestContext req)
        {
            // Managing (create/update/delete/list) users and credentials within a tenant: system admins, or tenant admins in their own tenant.
            return req.Authentication.IsSystemAdmin || (req.Authentication.IsTenantAdmin && IsOwnTenant(req));
        }

        private bool CanReadTenant(RequestContext req)
        {
            // Any authenticated member of a tenant may read that tenant.
            return req.Authentication.IsSystemAdmin || IsOwnTenant(req);
        }

        private bool IsOwnUser(RequestContext req)
        {
            // Self-service: the target user record is the authenticated principal's own record.
            return IsOwnTenant(req)
                && req.UserGUID.HasValue
                && req.Authentication.UserGUID.HasValue
                && req.UserGUID.Value.Equals(req.Authentication.UserGUID.Value);
        }

        #endregion

        #region Tenant-Routes

        internal async Task<ResponseContext> TenantCreate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.Tenant == null) throw new ArgumentNullException(nameof(req.Tenant));
            if (!req.Authentication.IsSystemAdmin) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);
            TenantMetadata obj = await _LiteGraph.Tenant.Create(req.Tenant, token).ConfigureAwait(false);
            return new ResponseContext(req, obj);
        }

        internal async Task<ResponseContext> TenantOnboard(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.OnboardRequest == null) throw new ArgumentNullException(nameof(req.OnboardRequest));
            if (!req.Authentication.IsSystemAdmin) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);

            TenantOnboardRequest onboard = req.OnboardRequest;
            if (onboard.Tenant == null) throw new ArgumentException("A tenant definition is required to onboard a tenant.");

            List<UserMaster> users = onboard.Users ?? new List<UserMaster>();
            List<Credential> credentials = onboard.Credentials ?? new List<Credential>();
            List<Graph> graphs = onboard.Graphs ?? new List<Graph>();

            // Validate up front (fail fast) so that a rejected onboarding request does not leave a partially-created tenant behind.
            foreach (UserMaster user in users)
            {
                if (user == null) throw new ArgumentException("A null user was supplied in the onboarding request.");
                if (String.IsNullOrEmpty(user.Email)) throw new ArgumentException("Each onboarding user requires an email address.");
                if (String.IsNullOrEmpty(user.Password)) throw new ArgumentException("Each onboarding user requires a password.");
            }

            foreach (Credential credential in credentials)
            {
                if (credential == null) throw new ArgumentException("A null credential was supplied in the onboarding request.");
            }

            foreach (Graph graph in graphs)
            {
                if (graph == null) throw new ArgumentException("A null graph was supplied in the onboarding request.");
            }

            // A credential must reference a user within the tenant.  Because the tenant is new, the only candidates are
            // the users created by this same request, so at least one user is required when credentials are supplied.
            if (credentials.Count > 0 && users.Count < 1)
                throw new ArgumentException("Onboarding a credential requires at least one user in the request.");

            if (await _LiteGraph.Tenant.ExistsByGuid(onboard.Tenant.GUID, token).ConfigureAwait(false))
                return ResponseContext.FromError(req, ApiErrorEnum.Conflict, null, "A tenant with GUID " + onboard.Tenant.GUID + " already exists.");

            foreach (Credential credential in credentials)
            {
                if (!String.IsNullOrEmpty(credential.BearerToken))
                {
                    Credential existing = await _LiteGraph.Credential.ReadByBearerToken(credential.BearerToken, token).ConfigureAwait(false);
                    if (existing != null)
                        return ResponseContext.FromError(req, ApiErrorEnum.Conflict, null, "A credential with the supplied bearer token already exists.");
                }
            }

            TenantOnboardResponse response = new TenantOnboardResponse();
            response.Tenant = await _LiteGraph.Tenant.Create(onboard.Tenant, token).ConfigureAwait(false);

            HashSet<Guid> createdUserGuids = new HashSet<Guid>();
            Guid? firstUserGuid = null;
            foreach (UserMaster user in users)
            {
                user.TenantGUID = response.Tenant.GUID;
                UserMaster createdUser = await _LiteGraph.User.Create(user, token).ConfigureAwait(false);
                createdUserGuids.Add(createdUser.GUID);
                if (firstUserGuid == null) firstUserGuid = createdUser.GUID;
                response.Users.Add(UserMaster.Redact(_Serializer, createdUser));
            }

            foreach (Credential credential in credentials)
            {
                credential.TenantGUID = response.Tenant.GUID;

                // Link the credential to a user in the new tenant.  When the supplied user GUID does not match a user
                // created by this request (including the model default of a random GUID), fall back to the first user.
                if (!createdUserGuids.Contains(credential.UserGUID)) credential.UserGUID = firstUserGuid.Value;

                Credential createdCredential = await _LiteGraph.Credential.Create(credential, token).ConfigureAwait(false);
                response.Credentials.Add(createdCredential);
            }

            foreach (Graph graph in graphs)
            {
                graph.TenantGUID = response.Tenant.GUID;
                Graph createdGraph = await _LiteGraph.Graph.Create(graph, token).ConfigureAwait(false);
                response.Graphs.Add(createdGraph);
            }

            return new ResponseContext(req, response);
        }

        internal async Task<ResponseContext> TenantReadMany(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!req.Authentication.IsSystemAdmin) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);

            if (req.GUIDs == null || req.GUIDs.Count < 1)
            {
                EnumerationResult<TenantMetadata> er = await _LiteGraph.Tenant.Enumerate(EnumerationQueryFromRequest(req), token).ConfigureAwait(false);
                return new ResponseContext(req, er);
            }

            List<TenantMetadata> objs = new List<TenantMetadata>();

            await foreach (TenantMetadata tenant in _LiteGraph.Tenant.ReadByGuids(req.GUIDs, token).WithCancellation(token).ConfigureAwait(false))
            {
                objs.Add(tenant);
            }

            return new ResponseContext(req, EnumerationResultBuilder.FromList(objs, 0, req.MaxKeys));
        }

        internal async Task<ResponseContext> TenantEnumerate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!req.Authentication.IsSystemAdmin) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);
            if (req.EnumerationQuery == null) req.EnumerationQuery = new EnumerationRequest();
            EnumerationResult<TenantMetadata> er = await _LiteGraph.Tenant.Enumerate(req.EnumerationQuery, token).ConfigureAwait(false);
            return new ResponseContext(req, er);
        }

        internal async Task<ResponseContext> TenantRead(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!CanReadTenant(req)) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);
            TenantMetadata obj = await _LiteGraph.Tenant.ReadByGuid(req.TenantGUID.Value, token).ConfigureAwait(false);
            if (obj != null) return new ResponseContext(req, obj);
            else return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
        }

        internal async Task<ResponseContext> TenantStatistics(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!req.Authentication.IsSystemAdmin && req.TenantGUID == null) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);
            object obj = null;
            if (req.TenantGUID == null) obj = await _LiteGraph.Tenant.GetStatistics(token).ConfigureAwait(false);
            else obj = await _LiteGraph.Tenant.GetStatistics(req.TenantGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req, obj);
        }

        internal async Task<ResponseContext> TenantExists(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!CanReadTenant(req)) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);
            if (await _LiteGraph.Tenant.ExistsByGuid(req.TenantGUID.Value, token).ConfigureAwait(false)) return new ResponseContext(req);
            else return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
        }

        internal async Task<ResponseContext> TenantUpdate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.Tenant == null) throw new ArgumentNullException(nameof(req.Tenant));
            if (!CanManageTenant(req)) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);
            req.Tenant.GUID = req.TenantGUID.Value;
            TenantMetadata obj = await _LiteGraph.Tenant.Update(req.Tenant, token).ConfigureAwait(false);
            if (obj == null) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            return new ResponseContext(req, obj);
        }

        internal async Task<ResponseContext> TenantDelete(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!req.Authentication.IsSystemAdmin) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);
            await _LiteGraph.Tenant.DeleteByGuid(req.TenantGUID.Value, req.Force, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        #endregion

        #region User-Routes

        internal async Task<ResponseContext> UserCreate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.User == null) throw new ArgumentNullException(nameof(req.User));
            if (!CanManageAccounts(req)) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);
            req.User.TenantGUID = req.TenantGUID.Value;
            UserMaster obj = await _LiteGraph.User.Create(req.User, token).ConfigureAwait(false);
            return new ResponseContext(req, obj);
        }

        internal async Task<ResponseContext> UserReadMany(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!CanManageAccounts(req)) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);

            if (req.GUIDs == null || req.GUIDs.Count < 1)
            {
                EnumerationResult<UserMaster> er = await _LiteGraph.User.Enumerate(EnumerationQueryFromRequest(req), token).ConfigureAwait(false);
                return new ResponseContext(req, er);
            }

            List<UserMaster> objs = new List<UserMaster>();

            await foreach (UserMaster user in _LiteGraph.User.ReadByGuids(req.TenantGUID.Value, req.GUIDs, token).WithCancellation(token).ConfigureAwait(false))
            {
                objs.Add(user);
            }

            return new ResponseContext(req, EnumerationResultBuilder.FromList(objs, 0, req.MaxKeys));
        }

        internal async Task<ResponseContext> UserEnumerate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!CanManageAccounts(req)) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);
            if (req.EnumerationQuery == null) req.EnumerationQuery = new EnumerationRequest();
            EnumerationResult<UserMaster> er = await _LiteGraph.User.Enumerate(req.EnumerationQuery, token).ConfigureAwait(false);
            return new ResponseContext(req, er);
        }

        internal async Task<ResponseContext> UserRead(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!CanManageAccounts(req) && !IsOwnUser(req)) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);
            UserMaster obj = await _LiteGraph.User.ReadByGuid(req.TenantGUID.Value, req.UserGUID.Value, token).ConfigureAwait(false);
            if (obj != null) return new ResponseContext(req, obj);
            else return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
        }

        internal async Task<ResponseContext> UserExists(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!CanManageAccounts(req) && !IsOwnUser(req)) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);
            if (await _LiteGraph.User.ExistsByGuid(req.TenantGUID.Value, req.UserGUID.Value, token).ConfigureAwait(false)) return new ResponseContext(req);
            else return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
        }

        internal async Task<ResponseContext> UserUpdate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.User == null) throw new ArgumentNullException(nameof(req.User));
            if (!CanManageAccounts(req) && !IsOwnUser(req)) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);
            req.User.TenantGUID = req.TenantGUID.Value;
            UserMaster obj = await _LiteGraph.User.Update(req.User, token).ConfigureAwait(false);
            if (obj == null) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            return new ResponseContext(req, obj);
        }

        internal async Task<ResponseContext> UserDelete(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!CanManageAccounts(req)) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);
            await _LiteGraph.User.DeleteByGuid(req.TenantGUID.Value, req.UserGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> UserTenants(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            List<TenantMetadata> tenants = await _LiteGraph.User.ReadTenantsByEmail(req.Authentication.Email, token).ConfigureAwait(false);
            if (tenants != null && tenants.Count > 0) return new ResponseContext(req, EnumerationResultBuilder.FromList(tenants, req.Skip, req.MaxKeys));
            else return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
        }

        #endregion

        #region Credential-Routes

        internal async Task<ResponseContext> CredentialCreate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.Credential == null) throw new ArgumentNullException(nameof(req.Credential));
            if (!CanManageAccounts(req)) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);
            req.Credential.TenantGUID = req.TenantGUID.Value;

            if (!String.IsNullOrEmpty(req.Credential.BearerToken))
            {
                Credential existing = await _LiteGraph.Credential.ReadByBearerToken(req.Credential.BearerToken, token).ConfigureAwait(false);
                if (existing != null)
                    return ResponseContext.FromError(req, ApiErrorEnum.Conflict);
            }

            Credential obj = await _LiteGraph.Credential.Create(req.Credential, token).ConfigureAwait(false);
            return new ResponseContext(req, obj);
        }

        internal async Task<ResponseContext> CredentialReadMany(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!CanManageAccounts(req)) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);

            if (req.GUIDs == null || req.GUIDs.Count < 1)
            {
                EnumerationResult<Credential> er = await _LiteGraph.Credential.Enumerate(EnumerationQueryFromRequest(req), token).ConfigureAwait(false);
                return new ResponseContext(req, er);
            }

            List<Credential> objs = new List<Credential>();

            await foreach (Credential credential in _LiteGraph.Credential.ReadByGuids(req.TenantGUID.Value, req.GUIDs, token).WithCancellation(token).ConfigureAwait(false))
            {
                objs.Add(credential);
            }

            return new ResponseContext(req, EnumerationResultBuilder.FromList(objs, 0, req.MaxKeys));
        }

        internal async Task<ResponseContext> CredentialEnumerate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!CanManageAccounts(req)) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);
            if (req.EnumerationQuery == null) req.EnumerationQuery = new EnumerationRequest();
            EnumerationResult<Credential> er = await _LiteGraph.Credential.Enumerate(req.EnumerationQuery, token).ConfigureAwait(false);
            return new ResponseContext(req, er);
        }

        internal async Task<ResponseContext> CredentialRead(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!CanManageAccounts(req)) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);
            Credential obj = await _LiteGraph.Credential.ReadByGuid(req.TenantGUID.Value, req.CredentialGUID.Value, token).ConfigureAwait(false);
            if (obj != null) return new ResponseContext(req, obj);
            else return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
        }

        internal async Task<ResponseContext> CredentialExists(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!CanManageAccounts(req)) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);
            if (await _LiteGraph.Credential.ExistsByGuid(req.TenantGUID.Value, req.CredentialGUID.Value, token).ConfigureAwait(false)) return new ResponseContext(req);
            else return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
        }

        internal async Task<ResponseContext> CredentialUpdate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.Credential == null) throw new ArgumentNullException(nameof(req.Credential));
            if (!CanManageAccounts(req)) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);
            req.Credential.TenantGUID = req.TenantGUID.Value;
            Credential obj = await _LiteGraph.Credential.Update(req.Credential, token).ConfigureAwait(false);
            if (obj == null) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            return new ResponseContext(req, obj);
        }

        internal async Task<ResponseContext> CredentialDelete(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!CanManageAccounts(req)) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);
            await _LiteGraph.Credential.DeleteByGuid(req.TenantGUID.Value, req.CredentialGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> CredentialReadByBearerToken(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!req.Authentication.IsSystemAdmin) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);
            if (String.IsNullOrEmpty(req.BearerToken)) return ResponseContext.FromError(req, ApiErrorEnum.BadRequest);
            Credential obj = await _LiteGraph.Credential.ReadByBearerToken(req.BearerToken, token).ConfigureAwait(false);
            if (obj != null) return new ResponseContext(req, obj);
            else return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
        }

        internal async Task<ResponseContext> CredentialDeleteAllInTenant(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!req.Authentication.IsSystemAdmin) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);
            await _LiteGraph.Credential.DeleteAllInTenant(req.TenantGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> CredentialDeleteByUser(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!req.Authentication.IsSystemAdmin) return ResponseContext.FromError(req, ApiErrorEnum.AuthorizationFailed);
            await _LiteGraph.Credential.DeleteByUser(req.TenantGUID.Value, req.UserGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        #endregion

        #region Label-Routes

        internal async Task<ResponseContext> LabelCreate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.Label == null) throw new ArgumentNullException(nameof(req.Label));
            req.Label.TenantGUID = req.TenantGUID.Value;
            LabelMetadata obj = await _LiteGraph.Label.Create(req.Label, token).ConfigureAwait(false);
            return new ResponseContext(req, obj);
        }

        internal async Task<ResponseContext> LabelCreateMany(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.Labels == null || req.Labels.Count < 1) throw new ArgumentNullException(nameof(req.Labels));
            ResponseContext invalidReturnMode = InvalidBulkCreateReturnModeResponse(req);
            if (invalidReturnMode != null) return invalidReturnMode;
            foreach (LabelMetadata label in req.Labels) label.TenantGUID = req.TenantGUID.Value;
            List<LabelMetadata> obj = await _LiteGraph.Label.CreateMany(req.TenantGUID.Value, req.Labels, req.BulkCreateReturnMode, token).ConfigureAwait(false);
            return new ResponseContext(req, obj);
        }

        internal async Task<ResponseContext> LabelEnumerate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.EnumerationQuery == null) req.EnumerationQuery = new EnumerationRequest();
            req.EnumerationQuery.TenantGUID = req.TenantGUID;
            EnumerationResult<LabelMetadata> er = await _LiteGraph.Label.Enumerate(req.EnumerationQuery, token).ConfigureAwait(false);
            return new ResponseContext(req, er);
        }

        internal async Task<ResponseContext> LabelReadMany(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));

            if (req.GUIDs == null || req.GUIDs.Count < 1)
            {
                EnumerationResult<LabelMetadata> er = await _LiteGraph.Label.Enumerate(EnumerationQueryFromRequest(req), token).ConfigureAwait(false);
                return new ResponseContext(req, er);
            }

            List<LabelMetadata> objs = new List<LabelMetadata>();

            await foreach (LabelMetadata label in _LiteGraph.Label.ReadByGuids(req.TenantGUID.Value, req.GUIDs, token).WithCancellation(token).ConfigureAwait(false))
            {
                objs.Add(label);
            }

            return new ResponseContext(req, EnumerationResultBuilder.FromList(objs, 0, req.MaxKeys));
        }

        internal async Task<ResponseContext> LabelRead(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            LabelMetadata obj = await _LiteGraph.Label.ReadByGuid(req.TenantGUID.Value, req.LabelGUID.Value, token).ConfigureAwait(false);
            if (obj != null) return new ResponseContext(req, obj);
            else return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
        }

        internal async Task<ResponseContext> LabelExists(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (await _LiteGraph.Label.ExistsByGuid(req.TenantGUID.Value, req.LabelGUID.Value, token).ConfigureAwait(false)) return new ResponseContext(req);
            else return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
        }

        internal async Task<ResponseContext> LabelUpdate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.Label == null) throw new ArgumentNullException(nameof(req.Label));
            req.Label.TenantGUID = req.TenantGUID.Value;
            LabelMetadata obj = await _LiteGraph.Label.Update(req.Label, token).ConfigureAwait(false);
            if (obj == null) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            return new ResponseContext(req, obj);
        }

        internal async Task<ResponseContext> LabelDelete(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            await _LiteGraph.Label.DeleteByGuid(req.TenantGUID.Value, req.LabelGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> LabelDeleteMany(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            await _LiteGraph.Label.DeleteMany(req.TenantGUID.Value, req.GUIDs, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> LabelReadAllInTenant(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            EnumerationResult<LabelMetadata> er = await _LiteGraph.Label.Enumerate(EnumerationQueryFromRequest(req), token).ConfigureAwait(false);
            return new ResponseContext(req, er);
        }

        internal async Task<ResponseContext> LabelReadAllInGraph(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            List<LabelMetadata> objs = new List<LabelMetadata>();
            await foreach (LabelMetadata label in _LiteGraph.Label.ReadAllInGraph(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.Order,
                0,
                token).WithCancellation(token).ConfigureAwait(false))
            {
                objs.Add(label);
            }
            return new ResponseContext(req, EnumerationResultBuilder.FromList(objs, req.Skip, req.MaxKeys));
        }

        internal async Task<ResponseContext> LabelReadManyGraph(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            List<LabelMetadata> objs = new List<LabelMetadata>();
            await foreach (LabelMetadata label in _LiteGraph.Label.ReadManyGraph(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.Order,
                0,
                token).WithCancellation(token).ConfigureAwait(false))
            {
                objs.Add(label);
            }
            return new ResponseContext(req, EnumerationResultBuilder.FromList(objs, req.Skip, req.MaxKeys));
        }

        internal async Task<ResponseContext> LabelReadManyNode(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            List<LabelMetadata> objs = new List<LabelMetadata>();
            await foreach (LabelMetadata label in _LiteGraph.Label.ReadManyNode(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.NodeGUID.Value,
                req.Order,
                0,
                token).WithCancellation(token).ConfigureAwait(false))
            {
                objs.Add(label);
            }
            return new ResponseContext(req, EnumerationResultBuilder.FromList(objs, req.Skip, req.MaxKeys));
        }

        internal async Task<ResponseContext> LabelReadManyEdge(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            List<LabelMetadata> objs = new List<LabelMetadata>();
            await foreach (LabelMetadata label in _LiteGraph.Label.ReadManyEdge(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.EdgeGUID.Value,
                req.Order,
                0,
                token).WithCancellation(token).ConfigureAwait(false))
            {
                objs.Add(label);
            }
            return new ResponseContext(req, EnumerationResultBuilder.FromList(objs, req.Skip, req.MaxKeys));
        }

        internal async Task<ResponseContext> LabelDeleteAllInTenant(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            await _LiteGraph.Label.DeleteAllInTenant(req.TenantGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> LabelDeleteAllInGraph(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            await _LiteGraph.Label.DeleteAllInGraph(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> LabelDeleteGraphLabels(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            await _LiteGraph.Label.DeleteGraphLabels(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> LabelDeleteNodeLabels(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            await _LiteGraph.Label.DeleteNodeLabels(req.TenantGUID.Value, req.GraphGUID.Value, req.NodeGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> LabelDeleteEdgeLabels(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            await _LiteGraph.Label.DeleteEdgeLabels(req.TenantGUID.Value, req.GraphGUID.Value, req.EdgeGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        #endregion

        #region Tag-Routes

        internal async Task<ResponseContext> TagCreate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.Tag == null) throw new ArgumentNullException(nameof(req.Tag));
            req.Tag.TenantGUID = req.TenantGUID.Value;
            TagMetadata obj = await _LiteGraph.Tag.Create(req.Tag, token).ConfigureAwait(false);
            return new ResponseContext(req, obj);
        }

        internal async Task<ResponseContext> TagCreateMany(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.Tags == null || req.Tags.Count < 1) throw new ArgumentNullException(nameof(req.Tags));
            ResponseContext invalidReturnMode = InvalidBulkCreateReturnModeResponse(req);
            if (invalidReturnMode != null) return invalidReturnMode;
            foreach (TagMetadata tag in req.Tags) tag.TenantGUID = req.TenantGUID.Value;
            List<TagMetadata> obj = await _LiteGraph.Tag.CreateMany(req.TenantGUID.Value, req.Tags, req.BulkCreateReturnMode, token).ConfigureAwait(false);
            return new ResponseContext(req, obj);
        }

        internal async Task<ResponseContext> TagEnumerate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.EnumerationQuery == null) req.EnumerationQuery = new EnumerationRequest();
            req.EnumerationQuery.TenantGUID = req.TenantGUID;
            EnumerationResult<TagMetadata> er = await _LiteGraph.Tag.Enumerate(req.EnumerationQuery, token).ConfigureAwait(false);
            return new ResponseContext(req, er);
        }

        internal async Task<ResponseContext> TagReadMany(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));

            if (req.GUIDs == null || req.GUIDs.Count < 1)
            {
                EnumerationResult<TagMetadata> er = await _LiteGraph.Tag.Enumerate(EnumerationQueryFromRequest(req), token).ConfigureAwait(false);
                return new ResponseContext(req, er);
            }

            List<TagMetadata> objs = new List<TagMetadata>();

            await foreach (TagMetadata tag in _LiteGraph.Tag.ReadByGuids(req.TenantGUID.Value, req.GUIDs, token).WithCancellation(token).ConfigureAwait(false))
            {
                objs.Add(tag);
            }

            return new ResponseContext(req, EnumerationResultBuilder.FromList(objs, 0, req.MaxKeys));
        }

        internal async Task<ResponseContext> TagRead(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            TagMetadata obj = await _LiteGraph.Tag.ReadByGuid(req.TenantGUID.Value, req.TagGUID.Value, token).ConfigureAwait(false);
            if (obj != null) return new ResponseContext(req, obj);
            else return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
        }

        internal async Task<ResponseContext> TagExists(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (await _LiteGraph.Tag.ExistsByGuid(req.TenantGUID.Value, req.TagGUID.Value, token).ConfigureAwait(false)) return new ResponseContext(req);
            else return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
        }

        internal async Task<ResponseContext> TagUpdate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.Tag == null) throw new ArgumentNullException(nameof(req.Tag));
            req.Tag.TenantGUID = req.TenantGUID.Value;
            TagMetadata obj = await _LiteGraph.Tag.Update(req.Tag, token).ConfigureAwait(false);
            if (obj == null) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            return new ResponseContext(req, obj);
        }

        internal async Task<ResponseContext> TagDelete(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            await _LiteGraph.Tag.DeleteByGuid(req.TenantGUID.Value, req.TagGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> TagDeleteMany(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            await _LiteGraph.Tag.DeleteMany(req.TenantGUID.Value, req.GUIDs, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> TagReadAllInTenant(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));

            EnumerationResult<TagMetadata> er = await _LiteGraph.Tag.Enumerate(EnumerationQueryFromRequest(req), token).ConfigureAwait(false);
            return new ResponseContext(req, er);
        }

        internal async Task<ResponseContext> TagReadAllInGraph(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));

            List<TagMetadata> objs = new List<TagMetadata>();

            await foreach (TagMetadata tag in _LiteGraph.Tag.ReadAllInGraph(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.Order,
                0,
                token).ConfigureAwait(false))
            {
                objs.Add(tag);
            }

            return new ResponseContext(req, EnumerationResultBuilder.FromList(objs, req.Skip, req.MaxKeys));
        }

        internal async Task<ResponseContext> TagReadManyGraph(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));

            List<TagMetadata> objs = new List<TagMetadata>();

            await foreach (TagMetadata tag in _LiteGraph.Tag.ReadManyGraph(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.Order,
                0,
                token).ConfigureAwait(false))
            {
                objs.Add(tag);
            }

            return new ResponseContext(req, EnumerationResultBuilder.FromList(objs, req.Skip, req.MaxKeys));
        }

        internal async Task<ResponseContext> TagReadManyNode(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));

            List<TagMetadata> objs = new List<TagMetadata>();

            await foreach (TagMetadata tag in _LiteGraph.Tag.ReadManyNode(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.NodeGUID.Value,
                req.Order,
                0,
                token).ConfigureAwait(false))
            {
                objs.Add(tag);
            }

            return new ResponseContext(req, EnumerationResultBuilder.FromList(objs, req.Skip, req.MaxKeys));
        }

        internal async Task<ResponseContext> TagReadManyEdge(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));

            List<TagMetadata> objs = new List<TagMetadata>();

            await foreach (TagMetadata tag in _LiteGraph.Tag.ReadManyEdge(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.EdgeGUID.Value,
                req.Order,
                0,
                token).ConfigureAwait(false))
            {
                objs.Add(tag);
            }

            return new ResponseContext(req, EnumerationResultBuilder.FromList(objs, req.Skip, req.MaxKeys));
        }

        internal async Task<ResponseContext> TagDeleteAllInTenant(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            await _LiteGraph.Tag.DeleteAllInTenant(req.TenantGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> TagDeleteAllInGraph(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            await _LiteGraph.Tag.DeleteAllInGraph(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> TagDeleteGraphTags(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            await _LiteGraph.Tag.DeleteGraphTags(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> TagDeleteNodeTags(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            await _LiteGraph.Tag.DeleteNodeTags(req.TenantGUID.Value, req.GraphGUID.Value, req.NodeGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> TagDeleteEdgeTags(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            await _LiteGraph.Tag.DeleteEdgeTags(req.TenantGUID.Value, req.GraphGUID.Value, req.EdgeGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        #endregion

        #region Vector-Routes

        internal async Task<ResponseContext> VectorCreate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.Vector == null) throw new ArgumentNullException(nameof(req.Vector));
            req.Vector.TenantGUID = req.TenantGUID.Value;
            VectorMetadata obj = await _LiteGraph.Vector.Create(req.Vector, token).ConfigureAwait(false);
            return new ResponseContext(req, obj);
        }

        internal async Task<ResponseContext> VectorCreateMany(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.Vectors == null || req.Vectors.Count < 1) throw new ArgumentNullException(nameof(req.Vectors));
            ResponseContext invalidReturnMode = InvalidBulkCreateReturnModeResponse(req);
            if (invalidReturnMode != null) return invalidReturnMode;
            List<VectorMetadata> obj = await _LiteGraph.Vector.CreateMany(req.TenantGUID.Value, req.Vectors, req.BulkCreateReturnMode, token).ConfigureAwait(false);
            return new ResponseContext(req, obj);
        }

        internal async Task<ResponseContext> VectorEnumerate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.EnumerationQuery == null) req.EnumerationQuery = new EnumerationRequest();
            req.EnumerationQuery.TenantGUID = req.TenantGUID;
            EnumerationResult<VectorMetadata> er = await _LiteGraph.Vector.Enumerate(req.EnumerationQuery, token).ConfigureAwait(false);
            return new ResponseContext(req, er);
        }

        internal async Task<ResponseContext> VectorReadMany(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));

            if (req.GUIDs == null || req.GUIDs.Count < 1)
            {
                EnumerationResult<VectorMetadata> er = await _LiteGraph.Vector.Enumerate(EnumerationQueryFromRequest(req), token).ConfigureAwait(false);
                return new ResponseContext(req, er);
            }

            List<VectorMetadata> objs = new List<VectorMetadata>();

            await foreach (VectorMetadata vector in _LiteGraph.Vector.ReadByGuids(req.TenantGUID.Value, req.GUIDs, token).WithCancellation(token).ConfigureAwait(false))
            {
                objs.Add(vector);
            }

            return new ResponseContext(req, EnumerationResultBuilder.FromList(objs, 0, req.MaxKeys));
        }

        internal async Task<ResponseContext> VectorRead(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            VectorMetadata obj = await _LiteGraph.Vector.ReadByGuid(req.TenantGUID.Value, req.VectorGUID.Value, token).ConfigureAwait(false);
            if (obj != null) return new ResponseContext(req, obj);
            else return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
        }

        internal async Task<ResponseContext> VectorExists(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (await _LiteGraph.Vector.ExistsByGuid(req.TenantGUID.Value, req.VectorGUID.Value, token).ConfigureAwait(false)) return new ResponseContext(req);
            else return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
        }

        internal async Task<ResponseContext> VectorUpdate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.Vector == null) throw new ArgumentNullException(nameof(req.Vector));
            req.Vector.TenantGUID = req.TenantGUID.Value;
            VectorMetadata obj = await _LiteGraph.Vector.Update(req.Vector, token).ConfigureAwait(false);
            if (obj == null) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            return new ResponseContext(req, obj);
        }

        internal async Task<ResponseContext> VectorDelete(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            await _LiteGraph.Vector.DeleteByGuid(req.TenantGUID.Value, req.VectorGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> VectorDeleteMany(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            await _LiteGraph.Vector.DeleteMany(req.TenantGUID.Value, req.GUIDs, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> VectorSearch(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.VectorSearchRequest == null) throw new ArgumentNullException(nameof(req.VectorSearchRequest));
            if (req.GraphGUID != null && !await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            List<VectorSearchResult> results = new List<VectorSearchResult>();
            await foreach (VectorSearchResult result in _LiteGraph.Vector.Search(req.VectorSearchRequest, token).WithCancellation(token).ConfigureAwait(false))
            {
                results.Add(result);
            }
            return new ResponseContext(req, EnumerationResultBuilder.FromList(results, req.Skip, req.MaxKeys));
        }

        internal async Task<ResponseContext> VectorReadAllInTenant(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));

            EnumerationResult<VectorMetadata> er = await _LiteGraph.Vector.Enumerate(EnumerationQueryFromRequest(req), token).ConfigureAwait(false);
            return new ResponseContext(req, er);
        }

        internal async Task<ResponseContext> VectorReadAllInGraph(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));

            List<VectorMetadata> objs = new List<VectorMetadata>();

            await foreach (VectorMetadata vector in _LiteGraph.Vector.ReadAllInGraph(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.Order,
                0,
                token).ConfigureAwait(false))
            {
                objs.Add(vector);
            }

            return new ResponseContext(req, EnumerationResultBuilder.FromList(objs, req.Skip, req.MaxKeys));
        }

        internal async Task<ResponseContext> VectorReadManyGraph(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));

            List<VectorMetadata> objs = new List<VectorMetadata>();

            await foreach (VectorMetadata vector in _LiteGraph.Vector.ReadManyGraph(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.Order,
                0,
                token).ConfigureAwait(false))
            {
                objs.Add(vector);
            }

            return new ResponseContext(req, EnumerationResultBuilder.FromList(objs, req.Skip, req.MaxKeys));
        }

        internal async Task<ResponseContext> VectorReadManyNode(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));

            List<VectorMetadata> objs = new List<VectorMetadata>();

            await foreach (VectorMetadata vector in _LiteGraph.Vector.ReadManyNode(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.NodeGUID.Value,
                req.Order,
                0,
                token).ConfigureAwait(false))
            {
                objs.Add(vector);
            }

            return new ResponseContext(req, EnumerationResultBuilder.FromList(objs, req.Skip, req.MaxKeys));
        }

        internal async Task<ResponseContext> VectorReadManyEdge(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));

            List<VectorMetadata> objs = new List<VectorMetadata>();

            await foreach (VectorMetadata vector in _LiteGraph.Vector.ReadManyEdge(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.EdgeGUID.Value,
                req.Order,
                0,
                token).ConfigureAwait(false))
            {
                objs.Add(vector);
            }

            return new ResponseContext(req, EnumerationResultBuilder.FromList(objs, req.Skip, req.MaxKeys));
        }

        internal async Task<ResponseContext> VectorDeleteAllInTenant(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            await _LiteGraph.Vector.DeleteAllInTenant(req.TenantGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> VectorDeleteAllInGraph(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            await _LiteGraph.Vector.DeleteAllInGraph(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> VectorDeleteGraphVectors(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            await _LiteGraph.Vector.DeleteGraphVectors(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> VectorDeleteNodeVectors(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            await _LiteGraph.Vector.DeleteNodeVectors(req.TenantGUID.Value, req.GraphGUID.Value, req.NodeGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> VectorDeleteEdgeVectors(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            await _LiteGraph.Vector.DeleteEdgeVectors(req.TenantGUID.Value, req.GraphGUID.Value, req.EdgeGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        #endregion

        #region Graph-Routes

        internal async Task<ResponseContext> GraphCreate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.Graph == null) throw new ArgumentNullException(nameof(req.Graph));
            req.Graph.TenantGUID = req.TenantGUID.Value;

            Graph graph = await _LiteGraph.Graph.Create(req.Graph, token).ConfigureAwait(false);
            return new ResponseContext(req, graph);
        }

        internal async Task<ResponseContext> GraphReadMany(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));

            if (req.GUIDs == null || req.GUIDs.Count < 1)
            {
                EnumerationResult<Graph> er = await _LiteGraph.Graph.Enumerate(EnumerationQueryFromRequest(req), token).ConfigureAwait(false);
                return new ResponseContext(req, er);
            }

            List<Graph> objs = new List<Graph>();

            await foreach (Graph graph in _LiteGraph.Graph.ReadByGuids(
                req.TenantGUID.Value,
                req.GUIDs,
                req.IncludeData,
                req.IncludeSubordinates,
                token).WithCancellation(token).ConfigureAwait(false))
            {
                objs.Add(graph);
            }

            return new ResponseContext(req, EnumerationResultBuilder.FromList(objs, 0, req.MaxKeys));
        }

        internal async Task<ResponseContext> GraphEnumerate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.EnumerationQuery == null) req.EnumerationQuery = new EnumerationRequest();
            req.EnumerationQuery.TenantGUID = req.TenantGUID;
            EnumerationResult<Graph> er = await _LiteGraph.Graph.Enumerate(req.EnumerationQuery, token).ConfigureAwait(false);
            return new ResponseContext(req, er);
        }

        internal async Task<ResponseContext> GraphExistence(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.ExistenceRequest == null) throw new ArgumentNullException(nameof(req.ExistenceRequest));
            if (!req.ExistenceRequest.ContainsExistenceRequest()) return ResponseContext.FromError(req, ApiErrorEnum.BadRequest, null, "No valid existence filters are present in the request.");
            ExistenceResult resp = await _LiteGraph.Batch.Existence(req.TenantGUID.Value, req.GraphGUID.Value, req.ExistenceRequest, token).ConfigureAwait(false);
            return new ResponseContext(req, resp);
        }

        internal async Task<ResponseContext> GraphSearch(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.SearchRequest == null) throw new ArgumentNullException(nameof(req.SearchRequest));
            SearchResult sresp = new SearchResult();
            List<Graph> graphs = new List<Graph>();
            await foreach (Graph graph in _LiteGraph.Graph.ReadMany(
                req.TenantGUID.Value,
                req.SearchRequest.Name,
                req.SearchRequest.Labels,
                req.SearchRequest.Tags,
                req.SearchRequest.Expr,
                req.SearchRequest.DataQuery,
                req.SearchRequest.Ordering,
                req.SearchRequest.Skip,
                req.SearchRequest.IncludeData,
                req.SearchRequest.IncludeSubordinates,
                token).WithCancellation(token).ConfigureAwait(false))
            {
                graphs.Add(graph);
            }
            sresp.Graphs = graphs;
            return new ResponseContext(req, sresp);
        }

        internal async Task<ResponseContext> GraphReadFirst(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.SearchRequest == null) throw new ArgumentNullException(nameof(req.ExistenceRequest));
            Graph graph = await _LiteGraph.Graph.ReadFirst(
                req.TenantGUID.Value,
                req.SearchRequest.Name,
                req.SearchRequest.Labels,
                req.SearchRequest.Tags,
                req.SearchRequest.Expr,
                req.SearchRequest.DataQuery,
                req.SearchRequest.Ordering,
                req.SearchRequest.IncludeData,
                req.SearchRequest.IncludeSubordinates,
                token).ConfigureAwait(false);

            if (graph != null) return new ResponseContext(req, graph);
            else return ResponseContext.FromError(req, ApiErrorEnum.NotFound, null, "No matching records found.");
        }

        internal async Task<ResponseContext> GraphRead(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            Graph graph = await _LiteGraph.Graph.ReadByGuid(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.IncludeData,
                req.IncludeSubordinates,
                token).ConfigureAwait(false);
            if (graph == null) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            else return new ResponseContext(req, graph);
        }

        internal async Task<ResponseContext> GraphStatistics(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            object obj = null;
            if (req.GraphGUID == null) obj = await _LiteGraph.Graph.GetStatistics(req.TenantGUID.Value, token).ConfigureAwait(false);
            else obj = await _LiteGraph.Graph.GetStatistics(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req, obj);
        }

        internal async Task<ResponseContext> GraphExists(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            Graph graph = await _LiteGraph.Graph.ReadByGuid(req.TenantGUID.Value, req.GraphGUID.Value, false, false, token).ConfigureAwait(false);
            if (graph == null) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            else return new ResponseContext(req);
        }

        internal async Task<ResponseContext> GraphUpdate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.Graph == null) throw new ArgumentNullException(nameof(req.Graph));
            req.Graph.TenantGUID = req.TenantGUID.Value;
            req.Graph = await _LiteGraph.Graph.Update(req.Graph, token).ConfigureAwait(false);
            if (req.Graph == null) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            else return new ResponseContext(req, req.Graph);
        }

        internal async Task<ResponseContext> GraphSubgraph(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.TenantGUID == null) return ResponseContext.FromError(req, ApiErrorEnum.BadRequest, null, "Tenant GUID is required.");
            if (req.GraphGUID == null) return ResponseContext.FromError(req, ApiErrorEnum.BadRequest, null, "Graph GUID is required.");
            if (req.NodeGUID == null) return ResponseContext.FromError(req, ApiErrorEnum.BadRequest, null, "Node GUID is required.");

            SearchResult result = await _LiteGraph.Graph.GetSubgraph(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.NodeGUID.Value,
                req.MaxDepth,
                req.MaxNodes,
                req.MaxEdges,
                req.IncludeData,
                req.IncludeSubordinates,
                token).ConfigureAwait(false);

            return new ResponseContext(req, result);
        }

        internal async Task<ResponseContext> GraphSubgraphStatistics(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.TenantGUID == null) return ResponseContext.FromError(req, ApiErrorEnum.BadRequest, null, "Tenant GUID is required.");
            if (req.GraphGUID == null) return ResponseContext.FromError(req, ApiErrorEnum.BadRequest, null, "Graph GUID is required.");
            if (req.NodeGUID == null) return ResponseContext.FromError(req, ApiErrorEnum.BadRequest, null, "Node GUID is required.");

            GraphStatistics stats = await _LiteGraph.Graph.GetSubgraphStatistics(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.NodeGUID.Value,
                req.MaxDepth,
                req.MaxNodes,
                req.MaxEdges,
                token).ConfigureAwait(false);

            return new ResponseContext(req, stats);
        }

        internal async Task<ResponseContext> GraphDelete(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);

            try
            {
                await _LiteGraph.Graph.DeleteByGuid(req.TenantGUID.Value, req.GraphGUID.Value, req.Force, token).ConfigureAwait(false);
                return new ResponseContext(req);
            }
            catch (InvalidOperationException ioe)
            {
                return ResponseContext.FromError(req, ApiErrorEnum.Conflict, null, ioe.Message);
            }
            catch (ArgumentException e)
            {
                return ResponseContext.FromError(req, ApiErrorEnum.BadRequest, null, e.Message);
            }
        }

        internal async Task<ResponseContext> GraphGexfExport(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));

            try
            {
                string xml = await _LiteGraph.RenderGraphAsGexf(
                    req.TenantGUID.Value,
                    req.GraphGUID.Value,
                    req.IncludeData,
                    req.IncludeSubordinates,
                    token).ConfigureAwait(false);

                return new ResponseContext(req, xml);
            }
            catch (ArgumentException)
            {
                return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            }
            catch (Exception e)
            {
                _Logging.Warn(_Header + "GEXF export exception:" + Environment.NewLine + e.ToString());
                return ResponseContext.FromError(req, ApiErrorEnum.InternalError);
            }
        }

        internal async Task<ResponseContext> GraphReadAllInTenant(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));

            EnumerationResult<Graph> er = await _LiteGraph.Graph.Enumerate(EnumerationQueryFromRequest(req), token).ConfigureAwait(false);
            return new ResponseContext(req, er);
        }

        internal async Task<ResponseContext> GraphDeleteAllInTenant(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            await _LiteGraph.Graph.DeleteAllInTenant(req.TenantGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        #endregion

        #region Node-Routes

        internal async Task<ResponseContext> NodeCreate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.Node == null) throw new ArgumentNullException(nameof(req.Node));
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            req.Node.TenantGUID = req.TenantGUID.Value;
            req.Node.GraphGUID = req.GraphGUID.Value;
            req.Node = await _LiteGraph.Node.Create(req.Node, token).ConfigureAwait(false);
            return new ResponseContext(req, req.Node);
        }

        internal async Task<ResponseContext> NodeCreateMany(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.Nodes == null) throw new ArgumentNullException(nameof(req.Nodes));
            ResponseContext invalidReturnMode = InvalidBulkCreateReturnModeResponse(req);
            if (invalidReturnMode != null) return invalidReturnMode;
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);

            try
            {
                req.Nodes = await _LiteGraph.Node.CreateMany(req.TenantGUID.Value, req.GraphGUID.Value, req.Nodes, req.BulkCreateReturnMode, token).ConfigureAwait(false);
                return new ResponseContext(req, req.Nodes);
            }
            catch (InvalidOperationException ioe)
            {
                return ResponseContext.FromError(req, ApiErrorEnum.Conflict, null, ioe.Message);
            }
        }

        internal async Task<ResponseContext> NodeReadMany(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));

            if (req.GUIDs == null || req.GUIDs.Count < 1)
            {
                EnumerationResult<Node> er = await _LiteGraph.Node.Enumerate(EnumerationQueryFromRequest(req), token).ConfigureAwait(false);
                return new ResponseContext(req, er);
            }

            List<Node> objs = new List<Node>();

            await foreach (Node node in _LiteGraph.Node.ReadByGuids(
                req.TenantGUID.Value,
                req.GUIDs,
                req.IncludeData,
                req.IncludeSubordinates,
                token).WithCancellation(token).ConfigureAwait(false))
            {
                objs.Add(node);
            }

            return new ResponseContext(req, EnumerationResultBuilder.FromList(objs, 0, req.MaxKeys));
        }

        internal async Task<ResponseContext> NodeEnumerate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.EnumerationQuery == null) req.EnumerationQuery = new EnumerationRequest();
            req.EnumerationQuery.TenantGUID = req.TenantGUID;
            req.EnumerationQuery.GraphGUID = req.GraphGUID;
            EnumerationResult<Node> er = await _LiteGraph.Node.Enumerate(req.EnumerationQuery, token).ConfigureAwait(false);
            return new ResponseContext(req, er);
        }

        internal async Task<ResponseContext> NodeSearch(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.SearchRequest == null) throw new ArgumentNullException(nameof(req.SearchRequest));

            SearchResult sresp = new SearchResult();
            sresp.Nodes = new List<Node>();
            await foreach (Node node in _LiteGraph.Node.ReadMany(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.SearchRequest.Name,
                req.SearchRequest.Labels,
                req.SearchRequest.Tags,
                req.SearchRequest.Expr,
                req.SearchRequest.DataQuery,
                req.SearchRequest.Ordering,
                req.SearchRequest.Skip,
                req.SearchRequest.IncludeData,
                req.SearchRequest.IncludeSubordinates,
                token).WithCancellation(token).ConfigureAwait(false))
            {
                sresp.Nodes.Add(node);
            }
            return new ResponseContext(req, sresp);
        }

        internal async Task<ResponseContext> NodeReadFirst(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.SearchRequest == null) throw new ArgumentNullException(nameof(req.SearchRequest));

            Node node = await _LiteGraph.Node.ReadFirst(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.SearchRequest.Name,
                req.SearchRequest.Labels,
                req.SearchRequest.Tags,
                req.SearchRequest.Expr,
                req.SearchRequest.DataQuery,
                req.SearchRequest.Ordering,
                req.SearchRequest.IncludeData,
                req.SearchRequest.IncludeSubordinates,
                token).ConfigureAwait(false);

            if (node != null) return new ResponseContext(req, node);
            else return ResponseContext.FromError(req, ApiErrorEnum.NotFound, null, "No matching records found.");
        }

        internal async Task<ResponseContext> NodeRead(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));

            Node node = await _LiteGraph.Node.ReadByGuid(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.NodeGUID.Value,
                req.IncludeData,
                req.IncludeSubordinates,
                token).ConfigureAwait(false);

            if (node == null) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            else return new ResponseContext(req, node);
        }

        internal async Task<ResponseContext> NodeExists(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            bool exists = await _LiteGraph.Node.ExistsByGuid(req.TenantGUID.Value, req.NodeGUID.Value, token).ConfigureAwait(false);
            if (exists) return new ResponseContext(req);
            else return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
        }

        internal async Task<ResponseContext> NodeUpdate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.Node == null) throw new ArgumentNullException(nameof(req.Node));
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            req.Node.TenantGUID = req.TenantGUID.Value;
            req.Node.GraphGUID = req.GraphGUID.Value;
            req.Node = await _LiteGraph.Node.Update(req.Node, token).ConfigureAwait(false);
            if (req.Node != null) return new ResponseContext(req, req.Node);
            else return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
        }

        internal async Task<ResponseContext> NodeDelete(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            if (!await _LiteGraph.Node.ExistsByGuid(req.TenantGUID.Value, req.NodeGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            await _LiteGraph.Node.DeleteByGuid(req.TenantGUID.Value, req.GraphGUID.Value, req.NodeGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> NodeDeleteAll(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            await _LiteGraph.Node.DeleteAllInGraph(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> NodeDeleteMany(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.GUIDs == null) throw new ArgumentNullException(nameof(req.GUIDs));
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            await _LiteGraph.Node.DeleteMany(req.TenantGUID.Value, req.GraphGUID.Value, req.GUIDs, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> NodeReadAllInTenant(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            EnumerationResult<Node> er = await _LiteGraph.Node.Enumerate(EnumerationQueryFromRequest(req), token).ConfigureAwait(false);
            return new ResponseContext(req, er);
        }

        internal async Task<ResponseContext> NodeReadAllInGraph(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            EnumerationResult<Node> er = await _LiteGraph.Node.Enumerate(EnumerationQueryFromRequest(req), token).ConfigureAwait(false);
            return new ResponseContext(req, er);
        }

        internal async Task<ResponseContext> NodeReadMostConnected(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            List<Node> objs = new List<Node>();
            await foreach (Node node in _LiteGraph.Node.ReadMostConnected(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                null,
                null,
                null,
                0,
                req.IncludeData,
                req.IncludeSubordinates,
                token).WithCancellation(token).ConfigureAwait(false))
            {
                objs.Add(node);
            }
            return new ResponseContext(req, EnumerationResultBuilder.FromList(objs, req.Skip, req.MaxKeys));
        }

        internal async Task<ResponseContext> NodeReadLeastConnected(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            List<Node> objs = new List<Node>();
            await foreach (Node node in _LiteGraph.Node.ReadLeastConnected(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                null,
                null,
                null,
                0,
                req.IncludeData,
                req.IncludeSubordinates,
                token).WithCancellation(token).ConfigureAwait(false))
            {
                objs.Add(node);
            }
            return new ResponseContext(req, EnumerationResultBuilder.FromList(objs, req.Skip, req.MaxKeys));
        }

        internal async Task<ResponseContext> NodeDeleteAllInTenant(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            await _LiteGraph.Node.DeleteAllInTenant(req.TenantGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        #endregion

        #region Edge-Routes

        internal async Task<ResponseContext> EdgeCreate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.Edge == null) throw new ArgumentNullException(nameof(req.Edge));
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            req.Edge.TenantGUID = req.TenantGUID.Value;
            req.Edge.GraphGUID = req.GraphGUID.Value;
            req.Edge = await _LiteGraph.Edge.Create(req.Edge, token).ConfigureAwait(false);
            return new ResponseContext(req, req.Edge);
        }

        internal async Task<ResponseContext> EdgeCreateMany(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.Edges == null) throw new ArgumentNullException(nameof(req.Edges));
            ResponseContext invalidReturnMode = InvalidBulkCreateReturnModeResponse(req);
            if (invalidReturnMode != null) return invalidReturnMode;
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);

            try
            {
                req.Edges = await _LiteGraph.Edge.CreateMany(req.TenantGUID.Value, req.GraphGUID.Value, req.Edges, req.BulkCreateReturnMode, token).ConfigureAwait(false);
                return new ResponseContext(req, req.Edges);
            }
            catch (KeyNotFoundException knfe)
            {
                return ResponseContext.FromError(req, ApiErrorEnum.NotFound, null, knfe.Message);
            }
            catch (InvalidOperationException ioe)
            {
                return ResponseContext.FromError(req, ApiErrorEnum.Conflict, null, ioe.Message);
            }
        }

        internal async Task<ResponseContext> EdgeReadMany(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));

            if (req.GUIDs == null || req.GUIDs.Count < 1)
            {
                EnumerationResult<Edge> er = await _LiteGraph.Edge.Enumerate(EnumerationQueryFromRequest(req), token).ConfigureAwait(false);
                return new ResponseContext(req, er);
            }

            List<Edge> objs = new List<Edge>();

            await foreach (Edge edge in _LiteGraph.Edge.ReadByGuids(
                req.TenantGUID.Value,
                req.GUIDs,
                req.IncludeData,
                req.IncludeSubordinates,
                token).WithCancellation(token).ConfigureAwait(false))
            {
                objs.Add(edge);
            }

            return new ResponseContext(req, EnumerationResultBuilder.FromList(objs, 0, req.MaxKeys));
        }

        internal async Task<ResponseContext> EdgeEnumerate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.EnumerationQuery == null) req.EnumerationQuery = new EnumerationRequest();
            req.EnumerationQuery.TenantGUID = req.TenantGUID;
            req.EnumerationQuery.GraphGUID = req.GraphGUID;
            EnumerationResult<Edge> er = await _LiteGraph.Edge.Enumerate(req.EnumerationQuery, token).ConfigureAwait(false);
            return new ResponseContext(req, er);
        }

        internal async Task<ResponseContext> EdgesBetween(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            req.Edges = new List<Edge>();
            await foreach (Edge edge in _LiteGraph.Edge.ReadEdgesBetweenNodes(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.FromGUID.Value,
                req.ToGUID.Value,
                null,
                null,
                null,
                req.Order,
                0,
                false,
                false,
                token).WithCancellation(token).ConfigureAwait(false))
            {
                req.Edges.Add(edge);
            }
            return new ResponseContext(req, EnumerationResultBuilder.FromList(req.Edges, req.Skip, req.MaxKeys));
        }

        internal async Task<ResponseContext> EdgesAmongNodes(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.EdgesAmongNodesRequest == null) throw new ArgumentException("A request body containing NodeGUIDs is required.");

            List<Edge> edges = new List<Edge>();
            await foreach (Edge edge in _LiteGraph.Edge.ReadEdgesAmongNodes(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.EdgesAmongNodesRequest.NodeGUIDs,
                req.EdgesAmongNodesRequest.MaxResults,
                token).WithCancellation(token).ConfigureAwait(false))
            {
                edges.Add(edge);
            }

            return new ResponseContext(req, edges);
        }

        internal async Task<ResponseContext> EdgeSearch(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.SearchRequest == null) throw new ArgumentNullException(nameof(req.SearchRequest));

            SearchResult sresp = new SearchResult();
            sresp.Edges = new List<Edge>();
            await foreach (Edge edge in _LiteGraph.Edge.ReadMany(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.SearchRequest.Name,
                req.SearchRequest.Labels,
                req.SearchRequest.Tags,
                req.SearchRequest.Expr,
                req.SearchRequest.DataQuery,
                req.SearchRequest.Ordering,
                req.SearchRequest.Skip,
                req.SearchRequest.IncludeData,
                req.SearchRequest.IncludeSubordinates,
                token).WithCancellation(token).ConfigureAwait(false))
            {
                sresp.Edges.Add(edge);
            }

            return new ResponseContext(req, sresp);
        }

        internal async Task<ResponseContext> EdgeReadFirst(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.SearchRequest == null) throw new ArgumentNullException(nameof(req.SearchRequest));

            Edge edge = await _LiteGraph.Edge.ReadFirst(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.SearchRequest.Name,
                req.SearchRequest.Labels,
                req.SearchRequest.Tags,
                req.SearchRequest.Expr,
                req.SearchRequest.DataQuery,
                req.SearchRequest.Ordering,
                req.SearchRequest.IncludeData,
                req.SearchRequest.IncludeSubordinates,
                token).ConfigureAwait(false);

            if (edge != null) return new ResponseContext(req, edge);
            else return ResponseContext.FromError(req, ApiErrorEnum.NotFound, null, "No matching records found.");
        }

        internal async Task<ResponseContext> EdgeRead(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            Edge edge = await _LiteGraph.Edge.ReadByGuid(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.EdgeGUID.Value,
                req.IncludeData,
                req.IncludeSubordinates,
                token).ConfigureAwait(false);
            if (edge == null) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            return new ResponseContext(req, edge);
        }

        internal async Task<ResponseContext> EdgeExists(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            if (await _LiteGraph.Edge.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, req.EdgeGUID.Value, token).ConfigureAwait(false)) return new ResponseContext(req);
            else return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
        }

        internal async Task<ResponseContext> EdgeUpdate(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.Edge == null) throw new ArgumentNullException(nameof(req.Edge));
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            req.Edge.TenantGUID = req.TenantGUID.Value;
            req.Edge.GraphGUID = req.GraphGUID.Value;
            req.Edge = await _LiteGraph.Edge.Update(req.Edge, token).ConfigureAwait(false);
            return new ResponseContext(req, req.Edge);
        }

        internal async Task<ResponseContext> EdgeDelete(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            if (!await _LiteGraph.Edge.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, req.EdgeGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            await _LiteGraph.Edge.DeleteByGuid(req.TenantGUID.Value, req.GraphGUID.Value, req.EdgeGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> EdgeDeleteAll(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            await _LiteGraph.Edge.DeleteAllInGraph(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> EdgeDeleteMany(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.GUIDs == null) throw new ArgumentNullException(nameof(req.GUIDs));
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            await _LiteGraph.Edge.DeleteMany(req.TenantGUID.Value, req.GraphGUID.Value, req.GUIDs, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> EdgeReadAllInTenant(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            EnumerationResult<Edge> er = await _LiteGraph.Edge.Enumerate(EnumerationQueryFromRequest(req), token).ConfigureAwait(false);
            return new ResponseContext(req, er);
        }

        internal async Task<ResponseContext> EdgeReadAllInGraph(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            EnumerationResult<Edge> er = await _LiteGraph.Edge.Enumerate(EnumerationQueryFromRequest(req), token).ConfigureAwait(false);
            return new ResponseContext(req, er);
        }

        internal async Task<ResponseContext> EdgeDeleteAllInTenant(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            await _LiteGraph.Edge.DeleteAllInTenant(req.TenantGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> EdgeDeleteNodeEdges(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            await _LiteGraph.Edge.DeleteNodeEdges(req.TenantGUID.Value, req.GraphGUID.Value, req.NodeGUID.Value, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        internal async Task<ResponseContext> EdgeDeleteNodeEdgesMany(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.GUIDs == null) throw new ArgumentNullException(nameof(req.GUIDs));
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            await _LiteGraph.Edge.DeleteNodeEdges(req.TenantGUID.Value, req.GraphGUID.Value, req.GUIDs, token).ConfigureAwait(false);
            return new ResponseContext(req);
        }

        #endregion

        #region Routes-and-Traversal

        internal async Task<ResponseContext> EdgesFromNode(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            List<Edge> edgesFrom = new List<Edge>();
            await foreach (Edge edge in _LiteGraph.Edge.ReadEdgesFromNode(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.NodeGUID.Value,
                null,
                null,
                null,
                req.Order,
                0,
                req.IncludeData,
                req.IncludeSubordinates,
                token).WithCancellation(token).ConfigureAwait(false))
            {
                edgesFrom.Add(edge);
            }
            return new ResponseContext(req, EnumerationResultBuilder.FromList(edgesFrom, req.Skip, req.MaxKeys));
        }

        internal async Task<ResponseContext> EdgesToNode(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            List<Edge> edgesTo = new List<Edge>();
            await foreach (Edge edge in _LiteGraph.Edge.ReadEdgesToNode(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.NodeGUID.Value,
                null,
                null,
                null,
                req.Order,
                0,
                req.IncludeData,
                req.IncludeSubordinates,
                token).WithCancellation(token).ConfigureAwait(false))
            {
                edgesTo.Add(edge);
            }
            return new ResponseContext(req, EnumerationResultBuilder.FromList(edgesTo, req.Skip, req.MaxKeys));
        }

        internal async Task<ResponseContext> AllEdgesToNode(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            SearchRequest search = req.SearchRequest;
            if (!String.IsNullOrWhiteSpace(search?.DataQuery))
                return ResponseContext.FromError(req, ApiErrorEnum.BadRequest, null, "DataQuery is not supported when reading a node's edges; use the edge search or enumerate APIs.");
            List<Edge> allEdges = new List<Edge>();
            await foreach (Edge edge in _LiteGraph.Edge.ReadNodeEdges(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.NodeGUID.Value,
                search?.Labels,
                search?.Tags,
                search?.Expr,
                search?.Ordering ?? req.Order,
                0,
                search != null ? search.IncludeData || req.IncludeData : req.IncludeData,
                search != null ? search.IncludeSubordinates || req.IncludeSubordinates : req.IncludeSubordinates,
                token).WithCancellation(token).ConfigureAwait(false))
            {
                allEdges.Add(edge);
            }
            return new ResponseContext(req, EnumerationResultBuilder.FromList(allEdges, search?.Skip ?? req.Skip, req.MaxKeys));
        }

        internal async Task<ResponseContext> NodeChildren(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            List<Node> nodes = new List<Node>();
            await foreach (Node node in _LiteGraph.Node.ReadChildren(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.NodeGUID.Value,
                token: token).WithCancellation(token).ConfigureAwait(false))
            {
                nodes.Add(node);
            }
            return new ResponseContext(req, EnumerationResultBuilder.FromList(nodes, req.Skip, req.MaxKeys));
        }

        internal async Task<ResponseContext> NodeParents(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            List<Node> parents = new List<Node>();
            await foreach (Node node in _LiteGraph.Node.ReadParents(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.NodeGUID.Value,
                token: token).WithCancellation(token).ConfigureAwait(false))
            {
                parents.Add(node);
            }
            return new ResponseContext(req, EnumerationResultBuilder.FromList(parents, req.Skip, req.MaxKeys));
        }

        internal async Task<ResponseContext> NodeNeighbors(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            List<Node> neighbors = new List<Node>();
            await foreach (Node node in _LiteGraph.Node.ReadNeighbors(
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.NodeGUID.Value,
                req.Order,
                0,
                token).WithCancellation(token).ConfigureAwait(false))
            {
                neighbors.Add(node);
            }
            return new ResponseContext(req, EnumerationResultBuilder.FromList(neighbors, req.Skip, req.MaxKeys));
        }

        internal async Task<ResponseContext> GetRoutes(RequestContext req, CancellationToken token = default)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            if (req.RouteRequest == null) throw new ArgumentNullException(nameof(req.RouteRequest));
            if (!await _LiteGraph.Graph.ExistsByGuid(req.TenantGUID.Value, req.GraphGUID.Value, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            if (!await _LiteGraph.Node.ExistsByGuid(req.TenantGUID.Value, req.RouteRequest.From, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);
            if (!await _LiteGraph.Node.ExistsByGuid(req.TenantGUID.Value, req.RouteRequest.To, token).ConfigureAwait(false)) return ResponseContext.FromError(req, ApiErrorEnum.NotFound);

            RouteResponse sresp = new RouteResponse();
            List<RouteDetail> routes = new List<RouteDetail>();
            await foreach (RouteDetail route in _LiteGraph.Node.ReadRoutes(
                SearchTypeEnum.DepthFirstSearch,
                req.TenantGUID.Value,
                req.GraphGUID.Value,
                req.RouteRequest.From,
                req.RouteRequest.To,
                req.RouteRequest.EdgeFilter,
                req.RouteRequest.NodeFilter,
                token).WithCancellation(token).ConfigureAwait(false))
            {
                routes.Add(route);
            }

            routes = routes.OrderBy(r => r.TotalCost).ToList();
            sresp.Routes = routes;
            sresp.Timestamp.End = DateTime.UtcNow;
            return new ResponseContext(req, sresp);
        }

        #endregion

        #endregion

        #region Private-Methods

        private static EnumerationRequest EnumerationQueryFromRequest(RequestContext req)
        {
            if (req == null) throw new ArgumentNullException(nameof(req));
            return new EnumerationRequest
            {
                TenantGUID = req.TenantGUID,
                GraphGUID = req.GraphGUID,
                MaxResults = req.MaxKeys,
                Skip = req.Skip,
                Ordering = req.Order,
                IncludeData = req.IncludeData,
                IncludeSubordinates = req.IncludeSubordinates,
                ContinuationToken = (!String.IsNullOrEmpty(req.ContinuationToken) ? Guid.Parse(req.ContinuationToken) : null)
            };
        }

        private static ResponseContext InvalidBulkCreateReturnModeResponse(RequestContext req)
        {
            if (req == null || String.IsNullOrEmpty(req.InvalidBulkCreateReturnMode)) return null;
            return ResponseContext.FromError(
                req,
                ApiErrorEnum.BadRequest,
                null,
                "Invalid bulk create return mode '" + req.InvalidBulkCreateReturnMode + "'. Valid values are 'full' and 'minimal'.");
        }

        private async Task<T> RecordedBackupOperation<T>(string operation, Func<Task<T>> action)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();

            try
            {
                T result = await action().ConfigureAwait(false);
                stopwatch.Stop();
                Observability?.RecordBackupOperation(operation, true, stopwatch.Elapsed.TotalMilliseconds);
                return result;
            }
            catch (Exception)
            {
                stopwatch.Stop();
                Observability?.RecordBackupOperation(operation, false, stopwatch.Elapsed.TotalMilliseconds);
                throw;
            }
        }

        #endregion

#pragma warning restore CS1998 // Async method lacks 'await' operators and will run synchronously
    }
}
