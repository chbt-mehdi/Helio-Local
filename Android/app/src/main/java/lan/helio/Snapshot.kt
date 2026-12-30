package lan.helio

import android.widget.LinearLayout
import org.json.JSONArray
import java.time.Instant
import java.time.ZoneId
import java.time.format.DateTimeFormatter
import java.util.Locale

data class Reading(val time:Long,val value:Double)
private val metrics=listOf(
    Triple("HR","Pouls · bpm","FF92A3"),Triple("RHR","Repos · bpm","C5F58B"),
    Triple("VFC","VFC · ms","A7BFFF"),Triple("O2","SpO₂ · %","6FE4D2")
)
fun snapshot(rows:JSONArray):Map<String,Reading>{
    val latest=mutableMapOf<String,Reading>()
    for(i in 0 until rows.length()){
        val row=rows.optJSONArray(i)?:continue
        val key=row.optString(0)
        if(metrics.none{it.first==key})continue
        val t=row.optLong(1)
        val v=row.optDouble(2)
        if(t>(latest[key]?.time?:0L)&&v.isFinite())latest[key]=Reading(t,v)
    }
    return latest
}
fun LinearLayout.displaySnapshot(data:Map<String,Reading>){
    removeAllViews()
    if(data.isEmpty())return
    words("ZEPP   /   DERNIÈRES MESURES ENVOYÉES",11,lime,14,true)
    val format=DateTimeFormatter.ofPattern("dd/MM · HH:mm",Locale.FRANCE).withZone(ZoneId.systemDefault())
    metrics.chunked(2).forEach{line->
        val row=group(9,horiz=true)
        line.forEachIndexed{i,(key,name,color)->
            val card=row.group(0,11,"242D3B","1B222E",weight=1f,left=i*8)
            val item=data[key]
            card.words(name,13,color,strong=true)
            card.words(if(item==null)"—" else String.format(Locale.FRANCE,"%.0f",item.value),24,"FFFFFF",3,true)
            card.words(if(item==null)"Indisponible" else format.format(Instant.ofEpochMilli(item.time)),12,muted,2)
        }
    }
    words("Aperçu temporaire de cet envoi. Les heures indiquent les relevés Zepp.",12,muted,10)
}
