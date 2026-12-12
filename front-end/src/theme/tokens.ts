export type ReskinMode = 'light' | 'dark'

export const reskinTokens = {
  fontFamily: '"Outfit", system-ui, -apple-system, BlinkMacSystemFont, sans-serif',
  radius: {
    small: 8,
    medium: 12,
    large: 16,
  },
  spacing: 8,
  breakpoints: {
    mobile: 375,
    tablet: 768,
    desktop: 1024,
    wide: 1440,
  },
  brand: {
    50: '#ecf3ff',
    100: '#dde9ff',
    200: '#c2d6ff',
    300: '#9cb9ff',
    400: '#7592ff',
    500: '#465fff',
    600: '#3641f5',
    700: '#2a31d8',
    800: '#252dae',
    900: '#262e89',
  },
  neutral: {
    50: '#f9fafb',
    100: '#f2f4f7',
    200: '#eaecf0',
    300: '#d0d5dd',
    400: '#98a2b3',
    500: '#667085',
    600: '#475467',
    700: '#344054',
    800: '#1d2939',
    900: '#101828',
  },
  semantic: {
    success: '#15803d',
    warning: '#b76b12',
    error: '#c2413b',
    info: '#2563a9',
  },
  shadows: {
    card: '0 1px 2px rgba(16, 24, 20, 0.04), 0 8px 24px rgba(16, 24, 20, 0.04)',
    raised: '0 12px 32px rgba(16, 24, 20, 0.10)',
    focus: '0 0 0 4px rgba(70, 95, 255, 0.12)',
  },
} as const

export const reskinPalette = {
  light: {
    primary: reskinTokens.brand[500],
    primaryLight: reskinTokens.brand[100],
    background: '#f9fafb',
    paper: '#ffffff',
    text: reskinTokens.neutral[800],
    secondaryText: reskinTokens.neutral[600],
    border: reskinTokens.neutral[200],
    hover: reskinTokens.neutral[100],
    focus: '#465fff',
  },
  dark: {
    primary: reskinTokens.brand[400],
    primaryLight: 'rgba(117, 146, 255, 0.14)',
    background: '#101828',
    paper: '#1d2939',
    text: '#f2f4f7',
    secondaryText: '#98a2b3',
    border: '#344054',
    hover: 'rgba(255, 255, 255, 0.05)',
    focus: '#7592ff',
  },
} as const
