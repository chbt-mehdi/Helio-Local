package lan.helio

import android.app.Activity
import android.content.Intent
import android.graphics.Color
import android.net.*
import android.os.Bundle
import android.widget.*
import androidx.health.connect.client.*
import androidx.health.connect.client.permission.HealthPermission
import androidx.health.connect.client.records.*
import androidx.health.connect.client.records.Record
import androidx.health.connect.client.records.metadata.DataOrigin
import androidx.health.connect.client.request.ReadRecordsRequest
import androidx.health.connect.client.time.TimeRangeFilter
import kotlinx.coroutines.*
import org.json.JSONArray
import java.io.*
import java.net.*
import java.security.MessageDigest
import java.security.cert.X509Certificate
import java.time.Instant
import javax.net.ssl.*
import kotlin.reflect.KClass

    suspend fun read(hc:HealthConnectClient,granted:Set<String>,hours:Int,progress:(String)->Unit,note:(String)->Unit):JSONArray {
        val end=Instant.now()
        val start=if(hours==168)java.time.LocalDate.now().minusDays(6).atStartOfDay(java.time.ZoneId.systemDefault()).toInstant() else end.minusSeconds(hours*3600L)
        val window=TimeRangeFilter.between(start,end)
        val out=JSONArray()
        fun add(k:String,t:Instant,x:Number){if(t.isBefore(end.minusSeconds(604200)))return;out.put(JSONArray().put(k).put(t.toEpochMilli()).put(x))}
        val details=mutableListOf<String>()
        suspend fun <T:Record> collect(name:String,type:KClass<T>, f:(T)->Unit){
            currentCoroutineContext().ensureActive()
            val before=out.length()
            val result=if(HealthPermission.getReadPermission(type) !in granted)"non autorisé" else try{
                withTimeout(11000L){
                    var next:String?=null
                    val seen=mutableSetOf<String>()
                    do {
                        currentCoroutineContext().ensureActive()
                        progress("Lecture • "+name+" • page "+(seen.size+1))
                        val page=hc.readRecords(ReadRecordsRequest(recordType=type,timeRangeFilter=window,
                            dataOriginFilter=setOf(DataOrigin("com.huami.watch.hmwatchmanager")),pageSize=500,pageToken=next))
                        page.records.forEach(f)
                        next=page.pageToken?.takeIf{it.isNotBlank()}
                        if(next!=null && (!seen.add(next) || seen.size>=100))error("Pagination")
                    }while(next!=null)
                }
                "OK"
            }catch(e:TimeoutCancellationException){"délai dépassé"}
             catch(e:CancellationException){throw e}
             catch(e:Exception){e.javaClass.simpleName}
            if(result!="OK")while(out.length()>before)out.remove(out.length()-1)
            details.add(name+" • "+(if(result=="OK")(out.length()-before).toString() else result))
            note(details.joinToString("\n"))
        }
        collect("Cœur",HeartRateRecord::class){r->r.samples.forEach{add("HR",it.time,it.beatsPerMinute)}}
        collect("VFC",HeartRateVariabilityRmssdRecord::class){add("VFC",it.time,it.heartRateVariabilityMillis)}
        collect("SpO₂",OxygenSaturationRecord::class){add("O2",it.time,it.percentage.value)}
        collect("Sommeil",SleepSessionRecord::class){session->
            add("NUIT",session.startTime,session.endTime.toEpochMilli())
            session.stages.forEach{stage->
                val kind=when(stage.stage){
                    1,3,7->"WAKE";2->"ASLEEP";4->"LIGHT";5->"DEEP";6->"REM";else->"UNKNOWN"
                }
                add(kind,stage.startTime,stage.endTime.toEpochMilli())
            }
        }
        collect("Au repos",RestingHeartRateRecord::class){add("RHR",it.time,it.beatsPerMinute)}
        collect("Respiration",RespiratoryRateRecord::class){add("BR",it.time,it.rate)}
        collect("Pas",StepsRecord::class){add("STEPS",it.startTime,it.count)}
        collect("Distance",DistanceRecord::class){add("DIST",it.startTime,it.distance.inMeters)}
        collect("Activité",ActiveCaloriesBurnedRecord::class){add("ACTIVE",it.startTime,it.energy.inKilocalories)}
        collect("Énergie totale",TotalCaloriesBurnedRecord::class){add("TOTAL",it.startTime,it.energy.inKilocalories)}
        collect("VO₂ max",Vo2MaxRecord::class){add("VO2",it.time,it.vo2MillilitersPerMinuteKilogram)}
        collect("Séances",ExerciseSessionRecord::class){if(it.endTime>it.startTime)add("EX",it.startTime,it.endTime.toEpochMilli())}
        return out
    }

