#!/usr/bin/env bash
set -euo pipefail

# Run BenchmarkDotNet suites quickly with joiner; keep artifacts out of repo
ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
SUITE="${1:-realsink}"

case "$SUITE" in
  governance)
    P="${ROOT_DIR}/BenchmarkSuite1/BenchmarkSuite1.csproj"
    EXTRA=(--join --runtimes net8.0)
    ;;
  realsink|*)
    P="${ROOT_DIR}/RealSinkBenchmarks/RealSinkBenchmarks.csproj"
    EXTRA=(--filter '*S1_*' --join)
    ;;
esac

if [ ! -f "$P" ]; then
  echo "Benchmark project not found: $P" >&2
  exit 1
fi

dotnet build "$P" -c Release >/dev/null
exec dotnet run --project "$P" -c Release --no-build -- "${EXTRA[@]}"
