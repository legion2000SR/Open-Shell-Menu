cd %2
..\..\..\build\bin\Setup\StartMenu.exe -saveadmx %1
..\..\..\build\bin\Setup\ClassicExplorerSettings.exe -saveadmx %1
cd ..
md PolicyDefinitions\%1
copy %2\*.adml PolicyDefinitions\%1
