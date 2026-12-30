package lan.helio
import android.app.job.*
import android.content.*
import android.net.*
import android.security.keystore.*
import androidx.health.connect.client.HealthConnectClient
import androidx.health.connect.client.permission.HealthPermission
import kotlinx.coroutines.*
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import java.net.*
import java.security.KeyStore
import java.util.Base64
import javax.crypto.*
import javax.crypto.spec.GCMParameterSpec
import javax.net.ssl.SSLException

private fun settings(c:Context)=c.getSharedPreferences("pc",Context.MODE_PRIVATE)
private val lock=Mutex()
private fun secret():SecretKey {
    val store=KeyStore.getInstance("AndroidKeyStore").apply{load(null)}
    val name="heliolocal02"
    return store.getKey(name,null) as? SecretKey ?: KeyGenerator.getInstance("AES","AndroidKeyStore").apply{
        init(KeyGenParameterSpec.Builder(name,KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT)
            .setBlockModes(KeyProperties.BLOCK_MODE_GCM).setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE).setKeySize(256).build())
    }.generateKey()
}
private fun protect(data:String):String{
    val c=Cipher.getInstance("AES/GCM/NoPadding");c.init(Cipher.ENCRYPT_MODE,secret())
    return Base64.getEncoder().encodeToString(c.iv+c.doFinal(data.toByteArray()))
}
private fun restore(text:String):List<String>{
    val b=Base64.getDecoder().decode(text)
    val c=Cipher.getInstance("AES/GCM/NoPadding")
    c.init(Cipher.DECRYPT_MODE,secret(),GCMParameterSpec(128,b.copyOfRange(0,12)))
    return String(c.doFinal(b,12,b.size-12)).split('|')
}
private fun wifi(c:Context):Network{
    val cm=c.getSystemService(ConnectivityManager::class.java)
    val net=cm.activeNetwork
    if(net==null || cm.getNetworkCapabilities(net)?.hasTransport(NetworkCapabilities.TRANSPORT_WIFI)!=true)throw NoRouteToHostException()
    return net
}
private fun exchange(c:Context,fields:List<String>,pair:Boolean,body:ByteArray,step:(String)->Unit):String{
    require(fields.size==4 && fields[0]=="HELIO2" && fields.drop(2).all{it.matches(Regex("[A-F0-9]{64}"))})
    val ip=fields[1]
    require(ip.split('.').size==4 && ip.split('.').all{it.toIntOrNull() in 0..255 && it.toInt().toString()==it})
    val addr=InetAddress.getByName(ip)
    require(addr.isSiteLocalAddress)
    return wifi(c).socketFactory.createSocket().use {
        transfer(it,addr,ip,fields[2],(if(pair)"P" else "D")+fields[3],body,step)
    }
}
suspend fun associate(c:Context,qr:String)=lock.withLock{
    val fields=qr.split('|')
    val token=exchange(c,fields,true,byteArrayOf()){}
    currentCoroutineContext().ensureActive()
    val value=protect(fields.take(3).joinToString("|")+"|"+token)
    schedule(c,0)
    check(settings(c).edit().putString("link",value).remove("last").remove("full").commit())
}
suspend fun sync(c:Context,background:Boolean,week:Boolean=false,short:Boolean=false,preview:((Map<String,Reading>)->Unit)?=null,step:(String)->Unit):String=lock.withLock{
    val prefs=settings(c)
    val link=prefs.getString("link",null)?:return@withLock "Scanne le QR du PC."
    val fields=restore(link)
    wifi(c)
    val hc=HealthConnectClient.getOrCreate(c)
    val granted=withTimeout(12000){hc.permissionController.getGrantedPermissions()}
    if(background && HealthPermission.PERMISSION_READ_HEALTH_DATA_IN_BACKGROUND !in granted)throw SecurityException()
    val now=System.currentTimeMillis()
    val hours=if(week)168 else if(short)3 else if(!background || now-prefs.getLong("full",0)>12*3600000L)48 else
        ((now-prefs.getLong("success",0))/3600000L+3).coerceIn(3,48).toInt()
    var detail=""
    val rows=read(hc,granted,hours,step){detail=it}
    if(rows.length()==0)return@withLock "Aucune entrée Zepp • $hours h\n$detail"
    val data=rows.toString().toByteArray()
    check(data.size<=8388608)
    currentCoroutineContext().ensureActive()
    if(prefs.getString("link",null)!=link || (background && prefs.getInt("interval",0)<=0))throw CancellationException()
    exchange(c,fields,false,data,step)
    val date=java.text.SimpleDateFormat("dd/MM HH:mm",java.util.Locale.FRANCE).format(java.util.Date())
    if(prefs.getString("link",null)==link){
        val edit=prefs.edit().putString("last","Dernier envoi confirmé • "+date).putLong("success",now)
        if(hours>=48 && !detail.contains("dépassé") && !detail.contains("Exception"))edit.putLong("full",now)
        edit.apply()
        preview?.invoke(snapshot(rows))
    }
    "Reçu sur le PC • $hours h\n$detail"
}
fun failure(e:Exception)=when(e){
    is SecurityException->"Vérifie les droits Santé Connect."
    is NoRouteToHostException->"Wi-Fi local indisponible."
    is SSLException->"Certificat refusé. Vérifie le PC."
    is ConnectException,is SocketTimeoutException->"PC inaccessible. Vérifie la réception et le Wi-Fi."
    is java.io.EOFException,is IllegalArgumentException->"Association refusée. Scanne un nouveau QR."
    else->"Échec • "+e.javaClass.simpleName
}
private const val PERIODIC=47651
private const val TRIAL=47652
private fun clock()=java.text.SimpleDateFormat("HH:mm:ss",java.util.Locale.FRANCE).format(java.util.Date())
private fun builder(c:Context,id:Int)=JobInfo.Builder(id,ComponentName(c,Hourly::class.java))
    .setRequiredNetwork(NetworkRequest.Builder().addTransportType(NetworkCapabilities.TRANSPORT_WIFI).build())
    .setRequiresBatteryNotLow(true)
fun schedule(c:Context,hours:Int){
    val scheduler=c.getSystemService(JobScheduler::class.java)
    if(hours>0){
        val job=builder(c,PERIODIC).setPeriodic(if(hours==15 || hours==30)hours*60000L else hours*3600000L).setPersisted(true).build()
        check(scheduler.schedule(job)==JobScheduler.RESULT_SUCCESS)
    }else scheduler.cancel(PERIODIC)
    scheduler.cancel(TRIAL)
    settings(c).edit().putInt("interval",hours).remove("attempt").remove("trial").apply()
}
fun trial(c:Context):String{
    val scheduler=c.getSystemService(JobScheduler::class.java)
    val prefs=settings(c)
    if(prefs.getInt("interval",0)<=0)return "Active la synchronisation automatique pour tester la lecture en arrière-plan."
    if(scheduler.getPendingJob(PERIODIC)==null)return "Programmation absente. Arrête puis réactive le mode automatique."
    val args=android.os.PersistableBundle().apply{putLong("created",android.os.SystemClock.elapsedRealtime())}
    val test=builder(c,TRIAL).setMinimumLatency(60000L).setExtras(args).build()
    check(scheduler.schedule(test)==JobScheduler.RESULT_SUCCESS)
    prefs.edit().putString("trial","Test demandé à "+clock()+" • en attente d’Android").apply()
    return "Retourne à l’accueil, puis verrouille le téléphone. Laisse Helio ouvert sur le PC."
}
class Hourly:JobService(){
    private val jobs=mutableMapOf<Int,Job>()
    override fun onStartJob(params:JobParameters):Boolean{
        val prefs=settings(this)
        if(prefs.getInt("interval",0)<=0)return false
        val test=params.jobId==TRIAL
        val field=if(test)"trial" else "attempt"
        val label=if(test)"Test" else "Dernier essai auto"
        if(test && android.os.SystemClock.elapsedRealtime()-params.extras.getLong("created")>600000L){
            prefs.edit().putString(field,"Test expiré • Android a différé la tâche de plus de 10 min.").apply()
            return false
        }
        prefs.edit().putString(field,label+" lancé à "+clock()+" • en cours").apply()
        jobs[params.jobId]=CoroutineScope(Dispatchers.IO).launch{
            val outcome=try {withTimeout(155000L){sync(this@Hourly,true){}}}
                catch(e:Exception){failure(e)}
            withContext(Dispatchers.Main){
                prefs.edit().putString(field,label+" • "+clock()+" • "+outcome.substringBefore("\n")).apply()
                jobs.remove(params.jobId)
                jobFinished(params,false)
            }
        }
        return true
    }
    override fun onStopJob(params:JobParameters):Boolean{
        jobs.remove(params.jobId)?.cancel()
        if(params.jobId==TRIAL && settings(this).getInt("interval",0)>0)
            settings(this).edit().putString("trial","Test interrompu par Android • "+clock()).apply()
        return false
    }
}


suspend fun desktopRequest(c:Context):Boolean=lock.withLock{
    val link=settings(c).getString("link",null)?:return@withLock false
    val f=restore(link)
    val ip=f[1]
    require(ip.matches(Regex("[0-9.]{7,15}")))
    val addr=InetAddress.getByName(ip)
    require(addr.isSiteLocalAddress && f[2].length==64)
    wifi(c).socketFactory.createSocket().use {
        transfer(it,addr,ip,f[2],"W"+f[3],byteArrayOf())=="SYNC"
    }
}
