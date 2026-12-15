# shellcheck shell=bash
# The names of infra/azdo's Terraform state in Azure Storage, built from TF_VAR_workload as
# infra/azdo's own names are, such as rg-<workload>-registry. init.sh, the bootstrap
# (infra/bootstrap/state-storage.sh) and apply-azdo-terraform's Keep errored.tfstate step all take
# them from here, the one file that builds them
# (docs/adr/0020-terraform-state-in-azure-storage-and-a-pinned-apply.md).
#
# Source it, never run it. It sets TF_STATE_RESOURCE_GROUP, TF_STATE_ACCOUNT, TF_STATE_CONTAINER
# and TF_STATE_KEY and prints nothing, or prints why and returns non-zero, which stops a caller
# that runs with set -e.

if [[ -z "${TF_VAR_workload:-}" ]]; then
  echo "Set TF_VAR_workload to the word in this environment's Azure resource names, as in rg-<workload>-registry." >&2
  return 1
fi

if [[ ! "st${TF_VAR_workload,,}tfstate" =~ ^[a-z0-9]{3,24}$ ]]; then
  echo "The state's storage account name, st<workload>tfstate, must be 3 to 24 lower-case letters and digits, so the workload must be at most 15 letters and digits." >&2
  return 1
fi

export TF_STATE_RESOURCE_GROUP="rg-${TF_VAR_workload}-state"
export TF_STATE_ACCOUNT="st${TF_VAR_workload,,}tfstate"
export TF_STATE_CONTAINER="tfstate"
export TF_STATE_KEY="azdo.tfstate"
