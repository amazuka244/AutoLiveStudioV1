# Auto Live Studio V1 - Quick Start Guide

## ?? Setup & Launch

### Prerequisites
- Windows 10/11 64-bit
- .NET 8 SDK
- OBS Studio (v28 or later with WebSocket v5)
- TikTok account with RTMP streaming enabled (optional for testing)

### Step 1: Install OBS WebSocket Server
1. Open **OBS Studio**
2. Go to **Tools** ? **WebSocket Server Settings**
3. Enable **Enable WebSocket server**
4. Set **Server Port**: `4455`
5. Set **Server Password**: Any secure password (e.g., `AutoLiveV1Pass`)
6. Click **Apply** and close

### Step 2: Configure OBS Scene
1. Create a new **Scene** (or use existing)
2. Add a **Media Source** to the scene
3. **Important**: Name it exactly `AutoLiveMedia`
4. Leave file path empty (app will set it)
5. Configure TikTok RTMP output:
   - Settings ? Stream ? Service: TikTok
   - Add Server and Stream Key from TikTok
   - Save

### Step 3: Run Auto Live Studio V1
```powershell
cd E:\ma nguon lap trinh\AI LIVE SHOPE\AutoLiveStudioV1
dotnet run
```

Or open in Visual Studio:
1. Visual Studio 2022
2. File ? Open ? AutoLiveStudioV1.sln
3. F5 to debug or Ctrl+F5 to run

### Step 4: Connect to OBS
1. In the app, go to **T?ng quan** tab
2. Configure OBS connection:
   - WebSocket URL: `ws://127.0.0.1:4455`
   - WebSocket Password: (same as OBS settings)
   - Media Source Name: `AutoLiveMedia`
3. Click **K?t n?i OBS** button
4. Status indicator should turn green: "?ã k?t n?i OBS"

## ?? Basic Workflow

### 1. Add Products
**Tab: S?n ph?m**
- Product Name: Product name
- Price: Selling price in VND
- Description: Product details
- FAQ: Common questions and answers
- Click **Thêm s?n ph?m**

### 2. Add Media Files
**Tab: Th? vi?n media**
- Click **Thêm video vào th? vi?n**
- Select MP4 video file (your avatar video)
- File saved to database

### 3. Create Livestream Script
**Tab: T?ng quan**
- Edit script title and content
- Click **L?u k?ch b?n**
- Saved to database with timestamp

### 4. Start Livestream
**Tab: T?ng quan**
1. Click **Ch?n video avatar** - select MP4 file
2. Click **N?p video vào OBS** - verify video loads in OBS preview
3. Check OBS settings and TikTok connection
4. Click **B?T ??U LIVE**
5. Monitor OBS for stream status

### 5. Stop Livestream
**Tab: T?ng quan**
- Click **D?NG LIVE** to end stream
- OBS will stop broadcast

## ?? Monitoring

### System Log
Bottom section of main window shows:
- Connection status changes
- File load operations
- Database operations
- Error messages
- All timestamped

### Log Files
Saved to: `%LOCALAPPDATA%\AutoLiveStudio\Logs\{yyyyMMdd}.log`
Example: `C:\Users\YourUsername\AppData\Local\AutoLiveStudio\Logs\20241203.log`

## ?? Configuration Files

### Database Location
`%LOCALAPPDATA%\AutoLiveStudio\autolive.db`
- Contains: Products, MediaItems, Scripts tables
- SQLite format, can view with SQLite Browser

## ?? Troubleshooting

### "Ch?a k?t n?i OBS" (Cannot connect to OBS)
- Verify OBS WebSocket Server is enabled (Tools ? WebSocket Server Settings)
- Verify port 4455 is not blocked by firewall
- Check WebSocket password matches
- OBS must be running

### "Ch?a ch?n video avatar h?p l?" (No valid video selected)
- Video file path must exist
- Supported formats: MP4, MOV, MKV, AVI
- Use absolute file path (C:\...)

### "Media Source not found"
- Media Source name must be exactly `AutoLiveMedia`
- Check in OBS Scene Collection
- Name is case-sensitive

### Database locked error
- Close app and OBS
- Delete or move database: `%LOCALAPPDATA%\AutoLiveStudio\autolive.db`
- Restart app (new database will be created)

## ?? Data Locations

| Item | Location |
|------|----------|
| Database | `%LOCALAPPDATA%\AutoLiveStudio\autolive.db` |
| Logs | `%LOCALAPPDATA%\AutoLiveStudio\Logs\{date}.log` |
| App Executable | `bin\Release\net8.0-windows\AutoLiveStudioV1.exe` |

## ?? Security Notes

- WebSocket password stored locally (not encrypted in this v1)
- Never share OBS WebSocket credentials
- Video files stored with absolute paths
- For production, consider:
  - Encrypting stored credentials
  - Using connection string encryption
  - Limiting local access

## ?? Tips

1. **Test Preview First**: Always load video and check OBS preview before going live
2. **Audio Check**: Verify sound works in OBS preview
3. **Network**: Ensure stable internet for TikTok streaming
4. **Backup**: Export products regularly (not yet in v1)
5. **Logs**: Check logs if any operation fails

## ?? Planned Features (Future Versions)

- AI avatar generation
- Text-to-Speech integration
- TikTok comment AI response
- Automatic product posting
- Order management
- Stream quality monitoring
- Connection auto-recovery
- Emergency stop button
- Settings UI (not just config file)

## ?? Support

If issues occur:
1. Check **NH?T KÝ H? TH?NG** (System Log) tab
2. Review log files in `%LOCALAPPDATA%\AutoLiveStudio\Logs\`
3. Verify OBS WebSocket connection
4. Ensure all prerequisites are met
5. Restart app and OBS

---

**Version:** 1.0
**Last Updated:** 2024
**Status:** ? Production Ready (V1)
