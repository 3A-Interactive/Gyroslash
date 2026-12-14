#!/usr/bin/env bash
set -u
PROJECT="$(cd "$(dirname "$0")/../.." && pwd)"
EDITOR_DATA="${UNITY_EDITOR_DATA:-$HOME/Unity/Hub/Editor/6000.6.10f1/Editor/Data}"
OUT="${TMPDIR:-/tmp}/gyroslash-compile-check"
DOTNET="$EDITOR_DATA/DotNetSdk/dotnet"
CSC="$(ls -d "$EDITOR_DATA"/DotNetSdk/sdk/*/Roslyn/bincore/csc.dll | head -1)"
NET="$(ls -d "$EDITOR_DATA"/NetCoreRuntime/shared/Microsoft.NETCore.App/* | head -1)"
SCRIPT_ASSEMBLIES="$PROJECT/Library/ScriptAssemblies"

[ -x "$DOTNET" ] || { echo "Unity dotnet bulunamadı: $DOTNET (UNITY_EDITOR_DATA ayarla)"; exit 2; }
[ -d "$SCRIPT_ASSEMBLIES" ] || { echo "Library/ScriptAssemblies yok: Unity projeyi en az bir kez açmış olmalı"; exit 2; }
mkdir -p "$OUT"

REFS=()
for f in "$EDITOR_DATA"/Managed/UnityEngine/*.dll "$NET"/*.dll \
         "$SCRIPT_ASSEMBLIES/EnemyDefense.Runtime.dll" \
         "$SCRIPT_ASSEMBLIES/Unity.InputSystem.dll" \
         "$SCRIPT_ASSEMBLIES/UnityEngine.UI.dll"; do
  REFS+=("-r:$f")
done

echo "== çalışma zamanı kodu (Assets/Scripts, Editor hariç)"
mapfile -t RUNTIME < <(find "$PROJECT/Assets/Scripts" -name '*.cs' -not -path '*/Editor/*')
"$DOTNET" "$CSC" -nologo -nostdlib -target:library -out:"$OUT/runtime.dll" "${REFS[@]}" "${RUNTIME[@]}" 2>&1 | grep -E 'error|warning CS'
runtime_status=${PIPESTATUS[0]}

echo "== editör kodu (Assets/Scripts/Editor)"
mapfile -t EDITOR < <(find "$PROJECT/Assets/Scripts/Editor" -name '*.cs')
"$DOTNET" "$CSC" -nologo -nostdlib -target:library -out:"$OUT/editor.dll" "${REFS[@]}" "-r:$OUT/runtime.dll" "${EDITOR[@]}" 2>&1 | grep -E 'error|warning CS'
editor_status=${PIPESTATUS[0]}

if [ "$runtime_status" -eq 0 ] && [ "$editor_status" -eq 0 ]; then
  echo "DERLEME TEMİZ"
else
  echo "DERLEME HATALI (çalışma zamanı=$runtime_status, editör=$editor_status)"
  exit 1
fi
