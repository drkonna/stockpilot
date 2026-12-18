import { definePreset } from '@primevue/themes'
import Aura from '@primevue/themes/aura'

// Palette built from the brand color #129dd5 (500): lighter tints above, darker shades below.
const brand = {
  50: '#f3fafd',
  100: '#e3f3fa',
  200: '#c1e6f4',
  300: '#94d3ec',
  400: '#54b8e1',
  500: '#129dd5',
  600: '#0f81af',
  700: '#0c688d',
  800: '#094f6b',
  900: '#06394d',
  950: '#04232f',
}

export const StockPilotPreset = definePreset(Aura, {
  // Square corners everywhere: every component reads its radius from these tokens.
  primitive: {
    borderRadius: { none: '0', xs: '0', sm: '0', md: '0', lg: '0', xl: '0' },
  },
  semantic: {
    primary: brand,
    colorScheme: {
      light: {
        // White text on 500 has only ~3.1:1 contrast, so filled controls use 600/700 (4.4:1 and 6.2:1).
        // The pure brand color stays for the logo, the active link and the focus ring.
        primary: {
          color: '{primary.600}',
          contrastColor: '#ffffff',
          hoverColor: '{primary.700}',
          activeColor: '{primary.800}',
        },
      },
    },
  },
})
