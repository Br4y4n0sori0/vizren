<?xml version="1.0" encoding="utf-8"?>
<!-- Drops Vizren.exe from the harvested files: Package.wxs installs it with its shortcuts. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform"
                xmlns:wix="http://wixtoolset.org/schemas/v4/wxs">
  <xsl:output method="xml" indent="yes" />
  <xsl:key name="mainExe" match="wix:Component[wix:File[substring(@Source, string-length(@Source) - 9) = 'Vizren.exe']]" use="@Id" />
  <xsl:template match="@*|node()"><xsl:copy><xsl:apply-templates select="@*|node()" /></xsl:copy></xsl:template>
  <xsl:template match="wix:Component[key('mainExe', @Id)]" />
  <xsl:template match="wix:ComponentRef[key('mainExe', @Id)]" />
</xsl:stylesheet>
