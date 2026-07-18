# AGGROW Brain

Shared multi-project AI knowledge platform.

## Local MVP task flow

Chạy API (không yêu cầu xác thực, chỉ dành cho local):

```powershell
dotnet run --project src/Brain.Api --urls http://localhost:5000
```

Chạy worker ở terminal khác (dùng cùng file queue):

```powershell
$env:AGY_QUEUE_FILE = "$pwd/.local/agy-queue.json"
dotnet run --project src/Brain.Worker
```

API cũng cần cùng biến `AGY_QUEUE_FILE` nếu muốn chỉ định đường dẫn; mặc định là `agy-queue.json` trong thư mục chạy. Gửi task và poll trạng thái:

```powershell
./scripts/brain-task.ps1 -Text "Summarize project risks"
```

Hợp đồng: `POST /api/v1/tasks` nhận `{ "text": "..." }`, trả `202` cùng `id`; `GET /api/v1/tasks/{id}` trả `state` (`queued`, `implementing`, `passed`, ...), payload và report; `GET /health/live` trả `{ status: "ok" }`.

Docker Compose hiện khởi động các dependency Postgres/Redis: `docker compose up -d`.
