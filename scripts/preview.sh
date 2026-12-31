#!/bin/sh

SCRIPT_PATH=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
ROOT_PATH=$(dirname "$SCRIPT_PATH")

dotnet watch --project "$ROOT_PATH/src/Blog/Blog.csproj" run -- preview
