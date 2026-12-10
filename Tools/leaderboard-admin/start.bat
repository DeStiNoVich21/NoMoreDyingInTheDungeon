@echo off
chcp 65001 >nul
title Leaderboard admin
cd /d "%~dp0"
where node >nul 2>nul
if errorlevel 1 (
  echo Node.js not found. Install Node 18+ from https://nodejs.org and run start.bat again.
  pause
  exit /b 1
)
node server.mjs
if errorlevel 1 pause
