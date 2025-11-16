# Agent Notes

## Testing

- Adaptive playback logic now lives in the pure C# core `HandTracking/Assets/Scripts/Playback/HandReplayCore.cs` with synthetic tests in `HandTracking/Assets/Tests/AdaptivePlayback/`.
- Close any open Unity Editor sessions for this project before running tests; the batch runner refuses to start if the project is already open.
- Run the edit-mode tests from the repo root with:
  ```
  /Applications/Unity/Hub/Editor/6000.0.62f1/Unity.app/Contents/MacOS/Unity \
    -batchmode -projectPath HandTracking \
    -runTests -testPlatform editmode \
    -testResults HandTracking/TestResults.xml -logFile -
  ```
- Alternatively, open the Unity Test Runner (Window ▶ General ▶ Test Runner) and execute the `AdaptivePlayback.Tests` suite.
- Test results are written to `HandTracking/TestResults.xml` when running via CLI; inspect this file if automation fails.
