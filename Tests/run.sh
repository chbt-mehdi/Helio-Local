set -eu
kotlinc -cp zxing.jar ../Android/app/src/main/java/lan/helio/Transfer.kt Client.kt -include-runtime -d client.jar
dotnet build
dotnet bin/Debug/net10.0/Test.dll >result.log &
pid=$!
sleep 3
java -cp client.jar:zxing.jar ClientKt "$(head -1 result.log)"
wait $pid
cat result.log
