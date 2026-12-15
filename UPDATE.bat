@echo off
chcp 65001 >nul
title Proamer Update
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0update-proamer.ps1"
if errorlevel 1 pause
