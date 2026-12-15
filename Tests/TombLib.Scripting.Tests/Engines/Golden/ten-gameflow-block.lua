-- MyLevel level

MyLevel = TEN.Flow.Level()

MyLevel.nameKey = "MyLevel"
MyLevel.scriptFile = "Scripts\\Levels\\MyLevel.lua"
MyLevel.ambientTrack = "5"
MyLevel.horizon1.enabled = true
MyLevel.levelFile = "Data\\MyLevel.ten"
MyLevel.loadScreenFile = "Screens\\loading.png"

TEN.Flow.AddLevel(MyLevel)