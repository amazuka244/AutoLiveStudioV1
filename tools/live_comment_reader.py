# -*- coding: utf-8 -*-
"""
Auto Live Studio — đầu đọc bình luận TikTok LIVE (sidecar).

Cách app dùng:
    python live_comment_reader.py <unique_id> [--sign-api-key <key>]

Script in ra stdout mỗi bình luận MỘT DÒNG JSON:
    {"type": "comment", "author": "...", "content": "..."}
    {"type": "status",  "message": "..."}
    {"type": "error",   "message": "..."}

Cơ chế: dùng thư viện TikTokLive (pip install TikTokLive) để nghe luồng
chat CÔNG KHAI của phòng live (đúng cơ chế các công cụ đọc chat cho
streamer vẫn dùng). Script KHÔNG đăng nhập tài khoản, KHÔNG dùng cookie,
KHÔNG gửi bình luận — chỉ đọc.

Lưu ý thực tế: TikTok yêu cầu "chữ ký" khi mở kết nối webcast. TikTokLive
xin chữ ký qua dịch vụ Euler Stream; nếu bị từ chối vì thiếu API key, lấy
key miễn phí tại eulerstream.com rồi truyền --sign-api-key hoặc đặt biến
môi trường EULER_API_KEY.
"""
import sys
import json


def emit(kind, **fields):
    payload = {"type": kind}
    payload.update(fields)
    print(json.dumps(payload, ensure_ascii=False), flush=True)


def main():
    if len(sys.argv) < 2 or not sys.argv[1].strip():
        emit("error", message="Thiếu unique_id của kênh TikTok (ví dụ: @tencuaban).")
        return 2
    unique_id = sys.argv[1].strip()
    if not unique_id.startswith("@"):
        unique_id = "@" + unique_id

    sign_key = ""
    if "--sign-api-key" in sys.argv:
        idx = sys.argv.index("--sign-api-key")
        if idx + 1 < len(sys.argv):
            sign_key = sys.argv[idx + 1].strip()

    try:
        from TikTokLive import TikTokLiveClient
        from TikTokLive.events import ConnectEvent, CommentEvent, DisconnectEvent
    except ImportError:
        emit("error", message="Chưa cài thư viện TikTokLive. Chạy: pip install TikTokLive")
        return 3

    import os
    if sign_key:
        os.environ.setdefault("EULER_API_KEY", sign_key)

    client = TikTokLiveClient(unique_id=unique_id)

    @client.on(ConnectEvent)
    async def on_connect(event):
        emit("status", message=f"Đã kết nối phòng live của {unique_id} (room {event.room_id}).")

    @client.on(CommentEvent)
    async def on_comment(event):
        try:
            author = ""
            if getattr(event, "user", None) is not None:
                author = getattr(event.user, "nickname", "") or getattr(event.user, "unique_id", "") or ""
            emit("comment", author=author, content=getattr(event, "comment", "") or "")
        except Exception as exc:  # một bình luận lỗi không được làm sập luồng
            emit("status", message=f"Bỏ qua một bình luận lỗi: {exc}")

    @client.on(DisconnectEvent)
    async def on_disconnect(event):
        emit("status", message="Mất kết nối phòng live (live đã kết thúc hoặc mạng gián đoạn).")

    emit("status", message=f"Đang kết nối tới phòng live của {unique_id}...")
    try:
        client.run()
    except Exception as exc:
        emit("error", message=f"Không kết nối được phòng live: {exc}. "
                               "Kiểm tra: kênh đang LIVE thật, unique_id đúng, "
                               "và nếu TikTok đòi chữ ký thì cần API key Euler Stream (miễn phí).")
        return 4
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
