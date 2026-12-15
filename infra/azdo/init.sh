#!/usr/bin/env bash
# Runs terraform init in infra/azdo, from any folder, with the state's storage account, container
# and key from state-names.sh. Pipeline apply-azdo-terraform and people both run it, so the flags
# never differ. -lockfile=readonly installs only the providers, versions and hashes that
# .terraform.lock.hcl records. Its arguments go on to terraform init, such as -reconfigure.
# It needs TF_VAR_workload (docs/adr/0020-terraform-state-in-azure-storage-and-a-pinned-apply.md).
#
# Usage: infra/azdo/init.sh [terraform init arguments]

set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

# shellcheck source=state-names.sh
source "$here/state-names.sh"

terraform -chdir="$here" init \
  -input=false \
  -lockfile=readonly \
  -backend-config="storage_account_name=$TF_STATE_ACCOUNT" \
  -backend-config="container_name=$TF_STATE_CONTAINER" \
  -backend-config="key=$TF_STATE_KEY" \
  "$@"
