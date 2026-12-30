@echo off
setlocal
set "ROOT_PATH=%~dp0.."
dotnet run --project "%ROOT_PATH%\src\Blog\Blog.csproj" -- preview
