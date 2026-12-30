# Azure VMs

The commands to create the two benchmark VMs, in PowerShell with the Azure CLI.

| VM | Size | CPU | Tests |
|---|---|---|---|
| `rs-amd` | `Standard_D8als_v7` | AMD EPYC 9V45 | GFNI, AVX-512, AVX2, SSSE3 |
| `rs-arm` | `Standard_D4pls_v6` | Azure Cobalt 100 | NEON |

## Create

```powershell
az login
az account set --subscription "<your subscription>"
ssh-keygen -t ed25519 -f "$HOME\.ssh\azure_reedsolomon"
az group create -n reedsolomon-rg -l <region>
```

```powershell
az vm create -g reedsolomon-rg -n rs-amd --size Standard_D8als_v7 --image Canonical:ubuntu-26_04-lts:server:latest --disk-controller-type NVMe --admin-username azureuser --authentication-type ssh --ssh-key-values "$HOME\.ssh\azure_reedsolomon.pub" --public-ip-sku Standard --nsg rs-amd-nsg --nsg-rule NONE
az vm create -g reedsolomon-rg -n rs-arm --size Standard_D4pls_v6 --image Canonical:ubuntu-26_04-lts:server-arm64:latest --admin-username azureuser --authentication-type ssh --ssh-key-values "$HOME\.ssh\azure_reedsolomon.pub" --public-ip-sku Standard --nsg rs-amd-nsg --nsg-rule NONE
```

## Allow SSH from this PC's address only

```powershell
az network nsg rule create -g reedsolomon-rg --nsg-name rs-amd-nsg -n ssh-from-home --priority 1000 --access Allow --protocol Tcp --destination-port-ranges 22 --source-address-prefixes "$(Invoke-RestMethod https://api.ipify.org)"
```

After your address changes:

```powershell
az network nsg rule update -g reedsolomon-rg --nsg-name rs-amd-nsg -n ssh-from-home --source-address-prefixes "$(Invoke-RestMethod https://api.ipify.org)"
```

## Enable auto-shutdown, every day at 21:00 UTC

The first command is needed once per subscription.

```powershell
az provider register -n Microsoft.DevTestLab --wait
az vm auto-shutdown -g reedsolomon-rg -n rs-amd --time 2100
az vm auto-shutdown -g reedsolomon-rg -n rs-arm --time 2100
```

## Install .NET and copy the code

Use `rs-arm` in the first line for the other VM.

```powershell
$vm = "azureuser@$(az vm show -d -g reedsolomon-rg -n rs-amd --query publicIps -o tsv)"
$key = "$HOME\.ssh\azure_reedsolomon"
ssh -i $key $vm "lscpu"
ssh -i $key $vm "sudo apt-get update && sudo apt-get install -y dotnet-sdk-10.0"
git bundle create ../reedsolomon.bundle HEAD
scp -i $key ../reedsolomon.bundle "${vm}:"
ssh -i $key $vm "git clone reedsolomon.bundle reedsolomon"
ssh -i $key $vm
```

## Test, on the VM

```bash
cd ~/reedsolomon
dotnet build ReedSolomon.slnx -c Release
tests=tests/ReedSolomon.NET.Tests/bin/Release/net10.0/ReedSolomon.NET.Tests

# rs-amd
REEDSOLOMON_EXPECTED_SIMD=gfni512 $tests
REEDSOLOMON_EXPECTED_SIMD=gfni256 DOTNET_EnableAVX512=0 $tests
REEDSOLOMON_EXPECTED_SIMD=avx2 DOTNET_EnableGFNI=0 $tests
REEDSOLOMON_EXPECTED_SIMD=ssse3 DOTNET_EnableAVX2=0 $tests

# rs-arm
REEDSOLOMON_EXPECTED_SIMD=neon $tests
```

## Benchmark, on the VM

```bash
dotnet run --project tests/ReedSolomon.NET.Benchmark -c Release -- --filter "*SerialEncodeBenchmarks*" "*.EncodeBenchmarks*"
```

Copy the results to this PC:

```powershell
scp -i $key -r "${vm}:reedsolomon/BenchmarkDotNet.Artifacts/results" .
```

## Stop, start, delete

```powershell
az vm deallocate -g reedsolomon-rg -n rs-amd
az vm start -g reedsolomon-rg -n rs-amd
az group delete -n reedsolomon-rg
```
