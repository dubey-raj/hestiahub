import { useEffect, useState } from 'react'
import {
  Box,
  Collapse,
  Divider,
  Drawer,
  IconButton,
  List,
  ListItemButton,
  ListItemText,
  Paper,
  Stack,
  Typography,
} from '@mui/material'
import type {
  WorkspaceDestination,
  WorkspaceNavigationItem,
} from './navigation'
import {
  ChevronDownIcon,
  DollarIcon,
  LayoutGridIcon,
  PieChartIcon,
  TableIcon,
  UserIcon,
} from '../ui/TailAdminIcons'

type AppSidebarProps = {
  items: readonly WorkspaceNavigationItem[]
  activeId: WorkspaceDestination | null
  collapsed: boolean
  mobileOpen: boolean
  onSelect: (id: WorkspaceDestination) => void
  onToggleCollapsed: () => void
  onMobileClose: () => void
}

function SidebarContent({
  items,
  activeId,
  collapsed,
  onSelect,
  onToggleCollapsed,
}: Omit<AppSidebarProps, 'mobileOpen' | 'onMobileClose'>) {
  const groups = [...new Set(items.map((item) => item.group))]
    .sort((left, right) => left === 'Insights' ? 1 : right === 'Insights' ? -1 : 0)
  const visibleItems = items.filter((item) => !item.hidden)
  const directItems = visibleItems.filter((item) => item.direct)
  const [openGroups, setOpenGroups] = useState(
    () => new Set<WorkspaceNavigationItem['group']>(['Administration']),
  )
  const icons = {
    Administration: LayoutGridIcon,
    'User Management': UserIcon,
    Records: UserIcon,
    Finance: DollarIcon,
    Insights: TableIcon,
  }

  useEffect(() => {
    setOpenGroups((current) => {
      const next = new Set(current)
      groups.forEach((group) => {
        if (group === 'Administration') next.add(group)
      })
      return next
    })
  }, [groups.join('|')])
  return (
    <Stack className="workspace-sidebar-content" height="100%">
      <Stack direction="row" alignItems="center" justifyContent="space-between" className="workspace-sidebar-brand">
        <Stack direction="row" alignItems="center" spacing={1.25} overflow="hidden">
          <Box className="workspace-sidebar-mark" aria-hidden="true">S</Box>
          {!collapsed && (
            <Box overflow="hidden">
              <Typography className="brand-name">Smart Society</Typography>
              <Typography className="brand-caption">Community workspace</Typography>
            </Box>
          )}
        </Stack>
        <IconButton
          size="small"
          onClick={onToggleCollapsed}
          aria-label={collapsed ? 'Expand navigation' : 'Collapse navigation'}
          className="workspace-collapse-button"
        >
          {collapsed ? '»' : '«'}
        </IconButton>
      </Stack>

      <Box flex={1} overflow="auto" className="workspace-sidebar-scroll">
        {directItems.map((item) => (
          <Box className="workspace-dashboard-entry" key={item.id}>
            <List disablePadding>
              <ListItemButton
                selected={item.id === activeId}
                onClick={() => onSelect(item.id)}
                className="workspace-nav-item workspace-nav-direct-item"
                title={collapsed ? item.label : undefined}
              >
                {item.id === 'platform-register'
                  ? <LayoutGridIcon className="workspace-nav-parent-icon" />
                  : item.id === 'platform-societies'
                    ? <UserIcon className="workspace-nav-parent-icon" />
                    : <PieChartIcon className="workspace-nav-parent-icon" />}
                {!collapsed && <ListItemText primary={item.label} />}
              </ListItemButton>
            </List>
          </Box>
        ))}
        {groups.map((group) => (
          <Box
            component="nav"
            aria-label={`${group} navigation`}
            key={group}
            className={`workspace-nav-group ${group === 'Insights' ? 'is-insights' : ''}`}
          >
            {(() => {
              const groupItems = visibleItems.filter((item) => item.group === group && !item.direct)
              if (!groupItems.length) return null
              const Icon = icons[group as keyof typeof icons]
              const open = openGroups.has(group)
              return <>
                <ListItemButton
                  className={`workspace-nav-parent ${open ? 'is-open' : ''}`}
                  onClick={() => {
                    if (collapsed) {
                      onToggleCollapsed()
                      setOpenGroups((current) => new Set(current).add(group))
                      return
                    }
                    setOpenGroups((current) => {
                      const next = new Set(current)
                      if (next.has(group)) next.delete(group)
                      else next.add(group)
                      return next
                    })
                  }}
                  aria-expanded={!collapsed && open}
                >
                  <Icon className="workspace-nav-parent-icon" />
                  {!collapsed && <>
                    <ListItemText primary={group} />
                    <ChevronDownIcon className="workspace-nav-chevron" />
                  </>}
                </ListItemButton>
                <Collapse in={!collapsed && open}>
                  <List disablePadding className="workspace-nav-children">
                    {groupItems.map((item) => (
                      <ListItemButton
                        key={item.id}
                        selected={item.id === activeId}
                        onClick={() => onSelect(item.id)}
                        className="workspace-nav-item"
                      >
                        <span className="workspace-nav-child-dot" aria-hidden="true" />
                        <ListItemText primary={item.label} />
                      </ListItemButton>
                    ))}
                  </List>
                </Collapse>
              </>
            })()}
          </Box>
        ))}
      </Box>
      <Divider />
    </Stack>
  )
}

export default function AppSidebar(props: AppSidebarProps) {
  const contentProps = {
    items: props.items,
    activeId: props.activeId,
    collapsed: props.collapsed,
    onSelect: props.onSelect,
    onToggleCollapsed: props.onToggleCollapsed,
  }
  return (
    <>
      <Paper
        component="aside"
        variant="outlined"
        className={`workspace-sidebar-desktop ${props.collapsed ? 'is-collapsed' : ''}`}
        square
      >
        <SidebarContent {...contentProps} />
      </Paper>
      <Drawer
        open={props.mobileOpen}
        onClose={props.onMobileClose}
        ModalProps={{ keepMounted: true }}
        className="workspace-sidebar-mobile"
        PaperProps={{ className: 'workspace-sidebar-mobile-paper' }}
      >
        <SidebarContent
          {...contentProps}
          collapsed={false}
          onSelect={(id) => {
            props.onSelect(id)
            props.onMobileClose()
          }}
        />
      </Drawer>
    </>
  )
}
