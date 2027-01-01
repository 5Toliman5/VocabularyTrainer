# WinForms installer for Windows x64

**Status:** the owner declared WinForms functionality final; the installer checks below remain open.

## Goal and scope

One setup wizard for the local WinForms: Windows x64, current user, no administrator rights and no separately installed .NET or SQL Server. Automatic update checks, signing and x86 are not part of the first version. The database and settings stay in the profile and are not part of the package or its removal; Desktop can use the same database.

## Behaviour and check

- A self-contained win-x64 publish includes .NET and SQLite. The wizard installs files into a user folder, creates a Start menu shortcut, offers a desktop shortcut and registers uninstall. The version comes from the WinForms project.
- Installing again with the same identifier updates the application; a running instance must be closed properly through Restart Manager. Uninstall removes application files and leaves the database, settings and backups.
- The build script checks for errors and for the Inno Setup compiler. The output is one Setup.exe; a silent install does not start the application.
- Check the build, install/reinstall/uninstall into a separate folder, a start on a separate database and the safety of test data. A clean Windows without .NET and an ordinary account without admin rights are checked separately; until then acceptance is not complete.

## Results

The `tools/winforms-installer/build.ps1` build passed: WinForms 0.10.0, self-contained win-x64, Inno Setup 6.7.4. An isolated test build with its own AppId was installed, reinstalled and removed in a separate folder; the installed application created an SQLite database with `--data`, and after uninstall the database file kept its SHA-256. The hidden test process was killed after an ordinary window close did not work. Not checked: the wizard in a live window, a running application during update, a clean Windows without .NET and an ordinary account without admin rights. The package is not signed. The Inno Setup compiler used is licensed for non-commercial use; check the applicable terms before commercial distribution.

Rebuild with card hints: an isolated installer with its own AppId was installed, reinstalled and removed; hashes of the installed application, Russian resources, SQLite and hostfxr matched the new publish. A separate test data file was unchanged. A clean Windows, an account without admin rights, the interactive wizard and updating a running program remain unchecked.

Build 1.0.0 passed. In an isolated install, test packages with their own AppId updated from 0.10.0 to 1.0.0; one uninstaller remained, and a test data file outside the install folder survived removal. This does not replace a check on a clean Windows and with a real database during update.
