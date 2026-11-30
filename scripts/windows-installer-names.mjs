// Velopack's asset index and installed changelog readers use this exact name.
export const legacyWindowsInstaller = 'MusicWindows-win-x64-Setup.exe';

export const versionedWindowsInstaller = version => `MusicWindows-${version}-win-x64-Setup.exe`;

// Either member of the versioned pair signals the new layout. An incomplete
// pair must not silently pass as a historical publication.
export function windowsDownloadName(version, assets) {
  const name = versionedWindowsInstaller(version);
  return assets.some(asset => asset.name === name || asset.name === `${name}.sha256`) ? name : legacyWindowsInstaller;
}