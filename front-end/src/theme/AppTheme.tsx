import { createTheme } from '@mui/material'
import type { PaletteMode, Theme } from '@mui/material'
import { reskinPalette, reskinTokens } from './tokens'

export function createAppTheme(mode: PaletteMode): Theme {
  const palette = reskinPalette[mode]
  return createTheme({
    palette: {
      mode,
      primary: { main: palette.primary, light: palette.primaryLight },
      background: { default: palette.background, paper: palette.paper },
      text: { primary: palette.text, secondary: palette.secondaryText },
      divider: palette.border,
      success: { main: reskinTokens.semantic.success },
      warning: { main: reskinTokens.semantic.warning },
      error: { main: reskinTokens.semantic.error },
      info: { main: reskinTokens.semantic.info },
    },
    shape: { borderRadius: reskinTokens.radius.medium },
    typography: {
      fontFamily: reskinTokens.fontFamily,
      h1: { fontWeight: 700, letterSpacing: '-0.04em' },
      h2: { fontWeight: 700, letterSpacing: '-0.035em' },
      h3: { fontWeight: 700, letterSpacing: '-0.025em' },
      h4: { fontWeight: 700, letterSpacing: '-0.025em' },
      h5: { fontWeight: 700, letterSpacing: '-0.02em' },
      h6: { fontWeight: 700, letterSpacing: '-0.015em' },
      button: { textTransform: 'none', fontWeight: 600 },
    },
    components: {
      MuiCssBaseline: {
        styleOverrides: {
          html: { minWidth: 320 },
          body: { minWidth: 320 },
          '::selection': { background: palette.primaryLight },
        },
      },
      MuiButton: {
        defaultProps: { disableElevation: true },
        styleOverrides: {
          root: {
            borderRadius: reskinTokens.radius.small,
            minHeight: 38,
            paddingInline: 16,
          },
        },
      },
      MuiPaper: {
        styleOverrides: {
          outlined: {
            borderColor: palette.border,
            backgroundImage: 'none',
          },
        },
      },
      MuiCard: {
        styleOverrides: {
          root: { borderRadius: reskinTokens.radius.large, backgroundImage: 'none' },
        },
      },
      MuiAlert: {
        styleOverrides: {
          root: { borderRadius: reskinTokens.radius.medium },
        },
      },
      MuiChip: {
        styleOverrides: {
          root: { borderRadius: 999, fontWeight: 600 },
        },
      },
      MuiTableCell: {
        styleOverrides: {
          head: {
            color: palette.secondaryText,
            fontWeight: 700,
            backgroundColor: mode === 'light' ? reskinTokens.neutral[50] : 'rgba(255, 255, 255, 0.03)',
          },
        },
      },
      MuiTabs: {
        styleOverrides: {
          indicator: { height: 3, borderRadius: 3 },
        },
      },
    },
  })
}
