#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
dotnet restore CueBridge.slnx
dotnet build CueBridge.slnx -c Debug --no-restore
dotnet test CueBridge.slnx -c Debug --no-build --logger 'trx;LogFilePrefix=local' --results-directory artifacts/test-results
git diff --check
