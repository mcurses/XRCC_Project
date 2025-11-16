# Agent Notes

## Testing

- The adaptive playback logic lives in the pure C# core `HandTracking/Assets/Scripts/Playback/HandReplayCore.cs`, and the unit tests reside in `Tests/AdaptivePlayback.CoreTests/`.
- Tests run entirely outside Unity via `dotnet test`. From the repo root:
  ```
  dotnet test Tests/AdaptivePlayback.CoreTests/AdaptivePlayback.CoreTests.csproj
  ```
- The test project links against `HandReplayCore.cs` directly and references Unity’s `UnityEngine.CoreModule.dll` from the installed editor (`/Applications/Unity/Hub/Editor/6000.0.62f1/...`). Update the `HintPath` in the `.csproj` if the Unity version/path changes.
- Because the tests use only synthetic data and the pure core, no scene/GameObject setup is necessary. Add more cases by extending `HandReplayCoreTests.cs`.
