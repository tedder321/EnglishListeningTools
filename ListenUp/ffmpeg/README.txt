Portable FFmpeg (optional)
============================

ListenUp can extract text-based embedded subtitles (e.g. SRT, ASS, WebVTT in MKV/MP4)
using ffmpeg and ffprobe next to the app.

1. Download a Windows build, for example "ffmpeg-release-essentials" from:
   https://www.gyan.dev/ffmpeg/builds/

2. From the extracted archive, copy these two files into this folder (ListenUp/ffmpeg/):

   - bin\ffmpeg.exe   -> ffmpeg.exe
   - bin\ffprobe.exe  -> ffprobe.exe

3. Rebuild the project. The build copies them to:

   {output}\ffmpeg\

If these files are missing, the app still runs; only "Extract embedded subtitle" and
auto-load of embedded text subtitles are unavailable. Image subtitles (PGS, VOBSUB, …)
are not supported.
