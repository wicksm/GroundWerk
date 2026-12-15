#!/usr/bin/env bash
# Makes the Azure Storage account that holds infra/azdo's Terraform state, its container, its
# grants, its delete lock and its blob logs. The admin account runs it once, through az login,
# before infra/azdo first moves its state there, and again after a change to this script.
# Whoever runs it sets TF_VAR_workload, which names the state, and TF_STATE_LOCATION, the Azure
# region it goes in, such as the one infra/azdo's registry is in, so no region is written in the
# repo. apply-azdo-terraform's identity never runs it.
#
# No Terraform root manages the account: a plan of infra/azdo must not be able to change or
# destroy the store of its own state, and the account would need state before it existed
# (docs/adr/0020-terraform-state-in-azure-storage-and-a-pinned-apply.md).
#
# Each step makes only what isn't there yet, so a second run changes nothing, and nothing here
# deletes anything. On an account that exists, it puts back any setting that can change in place
# and differs from the ones below, and stops, naming them, if any that can't change in place
# differs. It prints one line per step, and never an ID, a name, a key or a token: every az
# command that makes or changes something ends with -o none, and values are read only through
# --query and -o tsv into variables that are never printed.
#
# Usage: TF_VAR_workload=<workload> TF_STATE_LOCATION=<region> infra/bootstrap/state-storage.sh

set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

# shellcheck source=../azdo/state-names.sh
source "$here/../azdo/state-names.sh"

if [[ ! "${TF_STATE_LOCATION:-}" =~ ^[a-z0-9]+$ ]]; then
  echo "Set TF_STATE_LOCATION to the Azure region for the state, in lower-case letters and digits, such as the one infra/azdo's registry is in." >&2
  exit 1
fi

workspace="log-${TF_VAR_workload}-state"
blob_role="Storage Blob Data Contributor"

# Prints its arguments, which are settings' names, separated by commas
join_names() {
  local result="$1" name
  shift
  for name in "$@"; do
    result+=", $name"
  done
  printf '%s' "$result"
}

# The account's settings. Kind, SKU, location and DNS endpoint type can't change in place. Public
# network access stays on, since Microsoft-hosted agents can't reach a private endpoint.
account_kind="StorageV2"
account_sku="Standard_ZRS"
account_dns_endpoint_type="Standard"
account_shared_key_access="false"
account_min_tls_version="TLS1_2"
account_https_only="true"
account_blob_public_access="false"
account_cross_tenant_replication="false"
account_public_network_access="Enabled"
account_default_action="Allow"

# Before anything is made: the service principal that azdo-service-connection signs in as, found
# by the exact display name that infra/azdo/identities.tf gives its app registration. It must be
# the only match and hold Role Based Access Control Administrator at the subscription's scope, as
# identities.tf gives it, or this stops, having made and granted nothing.
subscription_id="$(az account show --query id -o tsv)"
subscription_scope="/subscriptions/${subscription_id}"

sp_count="$(az ad sp list --filter "displayName eq 'groundwerk-azdo'" --query 'length(@)' -o tsv)"
if [[ "$sp_count" != "1" ]]; then
  echo "Not exactly one service principal has apply-azdo-terraform's display name, so this made and granted nothing." >&2
  exit 1
fi
sp_id="$(az ad sp list --filter "displayName eq 'groundwerk-azdo'" --query '[0].id' -o tsv)"

# Only that list's exact scope, so a grant on a management group or a resource doesn't count
rbac_admin_count="$(az role assignment list \
  --assignee-object-id "$sp_id" \
  --scope "$subscription_scope" \
  --role "Role Based Access Control Administrator" \
  --query 'length(@)' -o tsv)"
if [[ "$rbac_admin_count" == "0" ]]; then
  echo "apply-azdo-terraform's service principal doesn't hold Role Based Access Control Administrator at the subscription's scope, as infra/azdo/identities.tf gives it, so this may be the wrong one, and this made and granted nothing." >&2
  exit 1
fi
echo "Found exactly one service principal for apply-azdo-terraform, holding Role Based Access Control Administrator at the subscription's scope."

user_id="$(az ad signed-in-user show --query id -o tsv)"

# 1. The resource providers that the account, the workspace and the diagnostic setting need
for namespace in Microsoft.Storage Microsoft.OperationalInsights Microsoft.Insights; do
  provider_state="$(az provider show --namespace "$namespace" --query registrationState -o tsv)"
  if [[ "$provider_state" == "Registered" ]]; then
    echo "Found resource provider $namespace registered."
  else
    az provider register --namespace "$namespace" --wait -o none
    echo "Registered resource provider $namespace."
  fi
done

# 2. The resource group
group_exists="$(az group exists --name "$TF_STATE_RESOURCE_GROUP" --query @ -o tsv)"
if [[ "${group_exists,,}" == "true" ]]; then
  echo "Found the state's resource group."
else
  az group create --name "$TF_STATE_RESOURCE_GROUP" --location "$TF_STATE_LOCATION" -o none
  echo "Made the state's resource group."
fi

# 3. The account's name, which must be free unless the account already exists
account_count="$(az storage account list --resource-group "$TF_STATE_RESOURCE_GROUP" \
  --query "length([?name=='${TF_STATE_ACCOUNT}'])" -o tsv)"
if [[ "$account_count" != "0" ]]; then
  echo "Found the state's storage account, so its name needs no check."
else
  name_available="$(az storage account check-name --name "$TF_STATE_ACCOUNT" --query nameAvailable -o tsv)"
  if [[ "${name_available,,}" != "true" ]]; then
    echo "The state's storage account name is taken, so this made no account. Storage account names are global, so choose another workload." >&2
    exit 1
  fi
  echo "Checked that the state's storage account name is free."
fi

# 4. The account, made with the settings above, or brought back to them
if [[ "$account_count" == "0" ]]; then
  az storage account create \
    --name "$TF_STATE_ACCOUNT" \
    --resource-group "$TF_STATE_RESOURCE_GROUP" \
    --location "$TF_STATE_LOCATION" \
    --kind "$account_kind" \
    --sku "$account_sku" \
    --allow-shared-key-access "$account_shared_key_access" \
    --min-tls-version "$account_min_tls_version" \
    --https-only "$account_https_only" \
    --allow-blob-public-access "$account_blob_public_access" \
    --allow-cross-tenant-replication "$account_cross_tenant_replication" \
    --dns-endpoint-type "$account_dns_endpoint_type" \
    --public-network-access "$account_public_network_access" \
    --default-action "$account_default_action" \
    -o none
  echo "Made the state's storage account."
else
  # One value per line, each as a string, so an unset one reads as null rather than an empty line
  current="$(az storage account show \
    --name "$TF_STATE_ACCOUNT" \
    --resource-group "$TF_STATE_RESOURCE_GROUP" \
    --query '[kind, sku.name, location, dnsEndpointType, allowSharedKeyAccess, minimumTlsVersion, enableHttpsTrafficOnly, allowBlobPublicAccess, allowCrossTenantReplication, publicNetworkAccess, networkRuleSet.defaultAction] | map(&to_string(@), @)' \
    -o tsv)"
  mapfile -t values <<< "$current"
  if [[ "${#values[@]}" -ne 11 ]]; then
    echo "Couldn't read the state's storage account's settings, so this changed nothing on it." >&2
    exit 1
  fi
  current_kind="${values[0]}"
  current_sku="${values[1]}"
  current_location="${values[2]}"
  current_dns_endpoint_type="${values[3]}"
  current_shared_key_access="${values[4]}"
  current_min_tls_version="${values[5]}"
  current_https_only="${values[6]}"
  current_blob_public_access="${values[7]}"
  current_cross_tenant_replication="${values[8]}"
  current_public_network_access="${values[9]}"
  current_default_action="${values[10]}"
  # Azure can leave dnsEndpointType out when it reads an account back, and one without it is Standard
  if [[ "$current_dns_endpoint_type" == "null" ]]; then current_dns_endpoint_type="Standard"; fi

  fixed_differ=()
  if [[ "$current_kind" != "$account_kind" ]]; then fixed_differ+=("kind"); fi
  if [[ "$current_sku" != "$account_sku" ]]; then fixed_differ+=("SKU"); fi
  if [[ "$current_location" != "$TF_STATE_LOCATION" ]]; then fixed_differ+=("location"); fi
  if [[ "$current_dns_endpoint_type" != "$account_dns_endpoint_type" ]]; then fixed_differ+=("DNS endpoint type"); fi
  if [[ "${#fixed_differ[@]}" -gt 0 ]]; then
    echo "The state's storage account differs from this script in settings that can't change in place, so this changed nothing on it: $(join_names "${fixed_differ[@]}")." >&2
    exit 1
  fi

  update_args=()
  updated=()
  if [[ "$current_shared_key_access" != "$account_shared_key_access" ]]; then
    update_args+=(--allow-shared-key-access "$account_shared_key_access")
    updated+=("shared key access")
  fi
  if [[ "$current_min_tls_version" != "$account_min_tls_version" ]]; then
    update_args+=(--min-tls-version "$account_min_tls_version")
    updated+=("minimum TLS version")
  fi
  if [[ "$current_https_only" != "$account_https_only" ]]; then
    update_args+=(--https-only "$account_https_only")
    updated+=("HTTPS only")
  fi
  if [[ "$current_blob_public_access" != "$account_blob_public_access" ]]; then
    update_args+=(--allow-blob-public-access "$account_blob_public_access")
    updated+=("blob public access")
  fi
  if [[ "$current_cross_tenant_replication" != "$account_cross_tenant_replication" ]]; then
    update_args+=(--allow-cross-tenant-replication "$account_cross_tenant_replication")
    updated+=("cross-tenant replication")
  fi
  if [[ "$current_public_network_access" != "$account_public_network_access" ]]; then
    update_args+=(--public-network-access "$account_public_network_access")
    updated+=("public network access")
  fi
  if [[ "$current_default_action" != "$account_default_action" ]]; then
    update_args+=(--default-action "$account_default_action")
    updated+=("network default action")
  fi

  if [[ "${#update_args[@]}" -eq 0 ]]; then
    echo "Found the state's storage account with its settings as this script sets them."
  else
    az storage account update \
      --name "$TF_STATE_ACCOUNT" \
      --resource-group "$TF_STATE_RESOURCE_GROUP" \
      "${update_args[@]}" \
      -o none
    echo "Put back the state's storage account's settings that differed from this script: $(join_names "${updated[@]}")."
  fi
fi

account_id="$(az storage account show --name "$TF_STATE_ACCOUNT" --resource-group "$TF_STATE_RESOURCE_GROUP" \
  --query id -o tsv)"

# 5. Blob versioning, and soft delete for blobs and for containers, each 30 days
retention_set="$(az storage account blob-service-properties show \
  --account-name "$TF_STATE_ACCOUNT" \
  --resource-group "$TF_STATE_RESOURCE_GROUP" \
  --query 'isVersioningEnabled == `true` && deleteRetentionPolicy.enabled == `true` && deleteRetentionPolicy.days == `30` && containerDeleteRetentionPolicy.enabled == `true` && containerDeleteRetentionPolicy.days == `30`' \
  -o tsv)"
if [[ "${retention_set,,}" == "true" ]]; then
  echo "Found blob versioning and 30 days' soft delete for blobs and containers on."
else
  az storage account blob-service-properties update \
    --account-name "$TF_STATE_ACCOUNT" \
    --resource-group "$TF_STATE_RESOURCE_GROUP" \
    --enable-versioning true \
    --enable-delete-retention true \
    --delete-retention-days 30 \
    --enable-container-delete-retention true \
    --container-delete-retention-days 30 \
    -o none
  echo "Turned on blob versioning and 30 days' soft delete for blobs and containers."
fi

# 6. The container, through the management plane, so the admin account needs no data role
container_exists="$(az storage container-rm exists \
  --storage-account "$TF_STATE_ACCOUNT" \
  --resource-group "$TF_STATE_RESOURCE_GROUP" \
  --name "$TF_STATE_CONTAINER" \
  --query exists -o tsv)"
if [[ "${container_exists,,}" == "true" ]]; then
  echo "Found the state's container."
else
  az storage container-rm create \
    --storage-account "$TF_STATE_ACCOUNT" \
    --resource-group "$TF_STATE_RESOURCE_GROUP" \
    --name "$TF_STATE_CONTAINER" \
    --public-access off \
    -o none
  echo "Made the state's container, with public access off."
fi

container_scope="${account_id}/blobServices/default/containers/${TF_STATE_CONTAINER}"

# 7. The data role on the container only, for the service principal checked before step 1 and for
# the signed-in admin account
grant_blob_role() {
  local principal_id="$1" principal_type="$2" who="$3" grant_count
  grant_count="$(az role assignment list \
    --assignee-object-id "$principal_id" \
    --scope "$container_scope" \
    --role "$blob_role" \
    --query 'length(@)' -o tsv)"
  if [[ "$grant_count" != "0" ]]; then
    echo "Found $blob_role on the state's container for $who."
  else
    az role assignment create \
      --assignee-object-id "$principal_id" \
      --assignee-principal-type "$principal_type" \
      --role "$blob_role" \
      --scope "$container_scope" \
      -o none
    echo "Gave $who $blob_role on the state's container."
  fi
}

grant_blob_role "$sp_id" ServicePrincipal "apply-azdo-terraform's service principal"
grant_blob_role "$user_id" User "the signed-in account"

# 8. A lock, so no one deletes the account by mistake
lock_count="$(az lock list \
  --resource-group "$TF_STATE_RESOURCE_GROUP" \
  --resource "$TF_STATE_ACCOUNT" \
  --resource-type Microsoft.Storage/storageAccounts \
  --query "length([?name=='state-cannot-delete'])" -o tsv)"
if [[ "$lock_count" != "0" ]]; then
  echo "Found the account's CanNotDelete lock."
else
  az lock create \
    --name state-cannot-delete \
    --lock-type CanNotDelete \
    --resource-group "$TF_STATE_RESOURCE_GROUP" \
    --resource "$TF_STATE_ACCOUNT" \
    --resource-type Microsoft.Storage/storageAccounts \
    -o none
  echo "Locked the account against deletion."
fi

# 9. The blob logs, in a workspace of their own
workspace_count="$(az monitor log-analytics workspace list \
  --resource-group "$TF_STATE_RESOURCE_GROUP" \
  --query "length([?name=='${workspace}'])" -o tsv)"
if [[ "$workspace_count" != "0" ]]; then
  echo "Found the state's Log Analytics workspace."
else
  az monitor log-analytics workspace create \
    --resource-group "$TF_STATE_RESOURCE_GROUP" \
    --workspace-name "$workspace" \
    --location "$TF_STATE_LOCATION" \
    --retention-time 30 \
    -o none
  echo "Made the state's Log Analytics workspace, keeping 30 days."
fi

workspace_id="$(az monitor log-analytics workspace show \
  --resource-group "$TF_STATE_RESOURCE_GROUP" \
  --workspace-name "$workspace" \
  --query id -o tsv)"

setting_count="$(az monitor diagnostic-settings list \
  --resource "${account_id}/blobServices/default" \
  --query "length([?name=='state-blob-logs'])" -o tsv)"
if [[ "$setting_count" != "0" ]]; then
  echo "Found the diagnostic setting that sends the blob logs to the workspace."
else
  az monitor diagnostic-settings create \
    --name state-blob-logs \
    --resource "${account_id}/blobServices/default" \
    --workspace "$workspace_id" \
    --logs '[{"category":"StorageRead","enabled":true},{"category":"StorageWrite","enabled":true},{"category":"StorageDelete","enabled":true}]' \
    -o none
  echo "Sent the blob logs' StorageRead, StorageWrite and StorageDelete to the workspace."
fi
