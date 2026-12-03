package io.github.marvinramm.taskunja.data.local

import android.content.Context
import androidx.room.Dao
import androidx.room.Database
import androidx.room.Query
import androidx.room.Room
import androidx.room.RoomDatabase
import androidx.room.Transaction
import androidx.room.TypeConverters
import androidx.room.Upsert
import kotlinx.coroutines.flow.Flow

@Dao
interface TaskDao {
    @Query("SELECT * FROM tasks WHERE pendingDelete = 0 AND done = 0")
    fun observeOpen(): Flow<List<TaskEntity>>

    @Query("SELECT * FROM tasks WHERE pendingDelete = 0 AND done = 0")
    suspend fun openTasks(): List<TaskEntity>

    @Query("SELECT * FROM tasks WHERE pendingDelete = 0 AND projectId = :projectId")
    fun observeByProject(projectId: Long): Flow<List<TaskEntity>>

    @Query("SELECT * FROM tasks WHERE id = :id")
    fun observe(id: Long): Flow<TaskEntity?>

    @Query("SELECT * FROM tasks WHERE id = :id")
    suspend fun get(id: Long): TaskEntity?

    @Query(
        "SELECT * FROM tasks WHERE pendingDelete = 0 AND (title LIKE '%' || :q || '%' OR description LIKE '%' || :q || '%' " +
            "OR identifier LIKE '%' || :q || '%' OR labels LIKE '%' || :q || '%') ORDER BY done, dueDate IS NULL, dueDate LIMIT 200"
    )
    fun search(q: String): Flow<List<TaskEntity>>

    @Query("SELECT * FROM tasks WHERE dirty = 1 OR labelsDirty = 1 OR pendingDelete = 1 ORDER BY id DESC")
    suspend fun pending(): List<TaskEntity>

    @Query("SELECT COUNT(*) FROM tasks WHERE dirty = 1 OR labelsDirty = 1 OR pendingDelete = 1")
    fun observePendingCount(): Flow<Int>

    @Query("SELECT projectId, COUNT(*) AS count FROM tasks WHERE pendingDelete = 0 AND done = 0 GROUP BY projectId")
    fun observeCounts(): Flow<List<ProjectCount>>

    @Upsert
    suspend fun upsert(task: TaskEntity)

    @Upsert
    suspend fun upsertAll(tasks: List<TaskEntity>)

    @Query("DELETE FROM tasks WHERE id = :id")
    suspend fun delete(id: Long)

    @Query("DELETE FROM tasks WHERE id > 0 AND syncStamp != :stamp AND dirty = 0 AND labelsDirty = 0 AND pendingDelete = 0")
    suspend fun deleteStale(stamp: Long)

    @Query("UPDATE tasks SET dirty = 1 WHERE projectId = :projectId")
    suspend fun markProjectDirty(projectId: Long)

    /** Removes the local copies of all tasks in these projects (project deleted or archived on the server). */
    @Query("DELETE FROM tasks WHERE projectId IN (:projectIds)")
    suspend fun deleteByProjects(projectIds: List<Long>)

    @Query("DELETE FROM tasks")
    suspend fun clear()

    @Transaction
    suspend fun replace(oldId: Long, task: TaskEntity) {
        delete(oldId)
        upsert(task)
    }
}

@Dao
interface ProjectDao {
    @Query("SELECT * FROM projects WHERE isArchived = 0 ORDER BY position, title")
    fun observeAll(): Flow<List<ProjectEntity>>

    @Query("SELECT * FROM projects WHERE isArchived = 0 ORDER BY position, title")
    suspend fun all(): List<ProjectEntity>

    @Query("SELECT * FROM projects WHERE id = :id")
    suspend fun get(id: Long): ProjectEntity?

    @Query("SELECT * FROM projects WHERE id = :id")
    fun observe(id: Long): Flow<ProjectEntity?>

    @Upsert
    suspend fun upsertAll(items: List<ProjectEntity>)

    @Query("DELETE FROM projects WHERE syncStamp != :stamp")
    suspend fun deleteStale(stamp: Long)

    @Query("DELETE FROM projects WHERE id IN (:ids)")
    suspend fun deleteIds(ids: List<Long>)

    @Query("DELETE FROM projects")
    suspend fun clear()
}

@Dao
interface LabelDao {
    @Query("SELECT * FROM labels ORDER BY title COLLATE NOCASE")
    fun observeAll(): Flow<List<LabelEntity>>

    @Query("SELECT * FROM labels ORDER BY title COLLATE NOCASE")
    suspend fun all(): List<LabelEntity>

    @Upsert
    suspend fun upsertAll(items: List<LabelEntity>)

    @Query("DELETE FROM labels WHERE syncStamp != :stamp")
    suspend fun deleteStale(stamp: Long)

    @Query("DELETE FROM labels")
    suspend fun clear()
}

@Database(entities = [TaskEntity::class, ProjectEntity::class, LabelEntity::class], version = 1, exportSchema = true)
@TypeConverters(Converters::class)
abstract class AppDatabase : RoomDatabase() {
    abstract fun tasks(): TaskDao
    abstract fun projects(): ProjectDao
    abstract fun labels(): LabelDao

    companion object {
        fun create(context: Context): AppDatabase =
            Room.databaseBuilder(context, AppDatabase::class.java, "taskunja.db")
                .fallbackToDestructiveMigration()
                .build()
    }
}
