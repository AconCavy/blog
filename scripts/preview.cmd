@echo off
setlocal
set "ROOT_PATH=%~dp0.."
dotnet watch --project "%ROOT_PATH%\src\Blog\Blog.csproj" run -- preview
