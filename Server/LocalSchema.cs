internal static class LocalSchema { internal static void Init(Db db){
    db.Exec("CREATE TABLE IF NOT EXISTS projects (id TEXT PRIMARY KEY, name TEXT NOT NULL, created TEXT NOT NULL)");
    db.Exec("CREATE TABLE IF NOT EXISTS parts (id TEXT PRIMARY KEY, project_id TEXT NOT NULL REFERENCES projects(id), number TEXT NOT NULL, name TEXT NOT NULL, vendor TEXT NOT NULL, model TEXT NOT NULL, kind TEXT NOT NULL, revision TEXT NOT NULL, evidence TEXT NOT NULL DEFAULT '', drawing TEXT NOT NULL, state TEXT NOT NULL DEFAULT '미확인', version INTEGER NOT NULL DEFAULT 1)");
    db.Exec("CREATE INDEX IF NOT EXISTS ix_parts_project ON parts(project_id)");
    db.Exec("CREATE TABLE IF NOT EXISTS history (id INTEGER PRIMARY KEY, project_id TEXT NOT NULL, part_id TEXT NOT NULL, version INTEGER NOT NULL, event TEXT NOT NULL, at TEXT NOT NULL)");
    BomQuantities.EnsureTable(db);BomWorkspaceCore.Init(db);
}}
