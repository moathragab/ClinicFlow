# Keep Google Sign-In & Tink / flutter_secure_storage classes intact under R8
-keep class com.google.android.gms.** { *; }
-keep class com.google.crypto.tink.** { *; }
-dontwarn com.google.crypto.tink.**
-dontwarn com.google.errorprone.annotations.**
-dontwarn javax.annotation.**
